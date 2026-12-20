using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.CNT.Rcl.Areas.CNT.ViewModels;
using tHerdBackend.CNT.Rcl.Helpers;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;
using X.PagedList.Extensions;

namespace tHerdBackend.CNT.Rcl.Areas.CNT.Controllers
{
	/// <summary>營養分析管理：營養素主檔</summary>
	[Area("CNT")]
	public class NutritionAnalytesController : Controller
	{
		private const string ListName = "NutritionAnalytes";
		private const int MaxKeywordLength = 100;
		private const int MaxPageSize = 100;
		private const int MaxPageNumber = 100_000;
		private const int MaxUnitOptions = 50;

		private readonly tHerdDBContext _db;
		private readonly ICurrentUser _currentUser;

		public NutritionAnalytesController(tHerdDBContext db, ICurrentUser currentUser)
		{
			_db = db;
			_currentUser = currentUser;
		}

		public IActionResult Index(string? keyword, int? categoryId, string? popular, int? page, int pageSize = 10,
			string sortField = "Category", string sortOrder = "asc")
		{
			pageSize = pageSize is > 0 and <= MaxPageSize ? pageSize : 10;
			var pageNumber = Math.Clamp(page ?? 1, 1, MaxPageNumber);
			keyword = (keyword ?? "").Trim();
			if (keyword.Length > MaxKeywordLength) keyword = keyword[..MaxKeywordLength];
			popular = popular is "yes" or "no" ? popular : "";

			var query = _db.CntAnalytes.AsNoTracking();
			if (keyword.Length > 0) query = query.Where(a => a.AnalyteName.Contains(keyword));
			if (categoryId.HasValue) query = query.Where(a => a.AnalyteCategoryId == categoryId.Value);
			if (popular.Length > 0) query = query.Where(a => a.IsPopular == (popular == "yes"));

			var asc = sortOrder == "asc";
			IOrderedQueryable<CntAnalyte> ordered = sortField switch
			{
				"AnalyteName" => asc ? query.OrderBy(a => a.AnalyteName) : query.OrderByDescending(a => a.AnalyteName),
				"IsPopular" => asc ? query.OrderBy(a => a.IsPopular) : query.OrderByDescending(a => a.IsPopular),
				_ => asc ? query.OrderBy(a => a.AnalyteCategoryId) : query.OrderByDescending(a => a.AnalyteCategoryId)
			};

			var items = ordered
				.ThenBy(a => a.AnalyteId)
				.Select(a => new AnalyteRowVM
				{
					AnalyteId = a.AnalyteId,
					AnalyteName = a.AnalyteName,
					CategoryName = a.AnalyteCategory.CategoryName,
					DefaultUnit = a.DefaultUnit,
					IsPopular = a.IsPopular,
					UsedCount = a.CntMeasurements.Count
				})
				.ToPagedList(pageNumber, pageSize);

			if (items.PageCount > 0 && pageNumber > items.PageCount)
				return Redirect(ListQuery.Page(HttpContext, items.PageCount));

			ListReturnUrl.Remember(HttpContext, ListName);
			return View(new AnalyteIndexVM
			{
				Items = items,
				Keyword = keyword,
				CategoryId = categoryId,
				Popular = popular,
				SortField = sortField,
				SortOrder = sortOrder,
				Categories = CategoryOptions()
			});
		}

		public IActionResult Create() => View("Form", FillOptions(new AnalyteFormVM()));

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Create(AnalyteFormVM model)
		{
			model.AnalyteId = 0;
			await ValidateAsync(model);
			if (!ModelState.IsValid) return View("Form", FillOptions(model));

			var analyte = new CntAnalyte
			{
				Creator = _currentUser.UserNumberId,
				CreatedDate = TaiwanTime.Now
			};
			Apply(model, analyte);
			_db.CntAnalytes.Add(analyte);
			return await SaveFormAsync(model, "營養素已新增", analyte);
		}

		public async Task<IActionResult> Edit(int id)
		{
			var analyte = await _db.CntAnalytes.AsNoTracking().FirstOrDefaultAsync(a => a.AnalyteId == id);
			if (analyte == null) return NotFound();

			return View("Form", FillOptions(new AnalyteFormVM
			{
				AnalyteId = analyte.AnalyteId,
				AnalyteName = analyte.AnalyteName,
				AnalyteCategoryId = analyte.AnalyteCategoryId,
				DefaultUnit = analyte.DefaultUnit,
				IsPopular = analyte.IsPopular
			}));
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Edit(int id, AnalyteFormVM model)
		{
			var analyte = await _db.CntAnalytes.FirstOrDefaultAsync(a => a.AnalyteId == id);
			if (analyte == null) return NotFound();

			model.AnalyteId = id;
			await ValidateAsync(model);
			if (!ModelState.IsValid) return View("Form", FillOptions(model));

			Apply(model, analyte);
			analyte.Reviser = _currentUser.UserNumberId;
			analyte.RevisedDate = TaiwanTime.Now;
			return await SaveFormAsync(model, "營養素已更新", analyte);
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete(int id)
		{
			var analyte = await _db.CntAnalytes.FirstOrDefaultAsync(a => a.AnalyteId == id);
			if (analyte == null) return NotFound();

			var used = await _db.CntMeasurements.CountAsync(m => m.AnalyteId == id);
			if (used > 0)
			{
				TempData["ErrorMessage"] = $"「{analyte.AnalyteName}」有 {used:N0} 筆營養數值在使用，不能刪除";
			}
			else
			{
				_db.CntAnalytes.Remove(analyte);
				try
				{
					await _db.SaveChangesAsync();
					TempData["SuccessMessage"] = "營養素已刪除";
				}
				catch (DbUpdateException)
				{
					TempData["ErrorMessage"] = "刪除失敗，這個營養素可能剛剛被使用了";
				}
			}
			return Redirect(ListReturnUrl.Build(HttpContext, Url, ListName));
		}

		private List<SelectListItem> CategoryOptions() => _db.CntAnalyteCategories.AsNoTracking()
			.OrderBy(c => c.AnalyteCategoryId)
			.Select(c => new SelectListItem(c.CategoryName, c.AnalyteCategoryId.ToString()))
			.ToList();

		private AnalyteFormVM FillOptions(AnalyteFormVM vm)
		{
			vm.Categories = CategoryOptions();
			vm.Units = _db.CntAnalytes.AsNoTracking()
				.Where(a => a.DefaultUnit != null && a.DefaultUnit != "")
				.Select(a => a.DefaultUnit)
				.Distinct()
				.OrderBy(u => u)
				.Take(MaxUnitOptions)
				.ToList();
			return vm;
		}

		private async Task ValidateAsync(AnalyteFormVM model)
		{
			model.AnalyteName = (model.AnalyteName ?? "").Trim();
			model.DefaultUnit = string.IsNullOrWhiteSpace(model.DefaultUnit) ? null : model.DefaultUnit.Trim();

			if (model.AnalyteCategoryId.HasValue
				&& !await _db.CntAnalyteCategories.AnyAsync(c => c.AnalyteCategoryId == model.AnalyteCategoryId))
				ModelState.AddModelError(nameof(model.AnalyteCategoryId), "營養素分類不存在");

			// 唯一索引是「分類＋名稱＋單位」
			if (await _db.CntAnalytes.AnyAsync(a => a.AnalyteId != model.AnalyteId
				&& a.AnalyteCategoryId == model.AnalyteCategoryId
				&& a.AnalyteName == model.AnalyteName
				&& (a.DefaultUnit ?? "") == (model.DefaultUnit ?? "")))
				ModelState.AddModelError(nameof(model.AnalyteName), "同一個分類已經有同名、同單位的營養素");
		}

		private static void Apply(AnalyteFormVM model, CntAnalyte analyte)
		{
			analyte.AnalyteName = model.AnalyteName;
			analyte.AnalyteCategoryId = model.AnalyteCategoryId!.Value;
			// 沒有單位的營養素有的存 NULL、有的存空字串；沒改單位時保留原值
			if (model.DefaultUnit != null || !string.IsNullOrWhiteSpace(analyte.DefaultUnit))
				analyte.DefaultUnit = model.DefaultUnit;
			analyte.IsPopular = model.IsPopular;
		}

		private async Task<IActionResult> SaveFormAsync(AnalyteFormVM model, string message, CntAnalyte analyte)
		{
			try
			{
				await _db.SaveChangesAsync();
			}
			catch (DbUpdateException)
			{
				ModelState.AddModelError(nameof(model.AnalyteName), "儲存失敗，同一個分類可能剛剛新增了同名、同單位的營養素");
				return View("Form", FillOptions(model));
			}

			TempData["SuccessMessage"] = message;
			return Redirect(ListReturnUrl.Build(HttpContext, Url, ListName, analyte.AnalyteId));
		}
	}
}
