using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.CNT.Rcl.Areas.CNT.ViewModels;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.CNT.Rcl.Areas.CNT.Controllers
{
	/// <summary>營養分析管理：食品分類與營養素分類（都只有名稱，放在同一頁）</summary>
	[Area("CNT")]
	public class NutritionCategoriesController : Controller
	{
		private const string Food = "food";
		private const string Analyte = "analyte";

		// 分類只有幾十筆，設個上限避免整張表無限制地撈
		private const int MaxRows = 500;

		private readonly tHerdDBContext _db;

		public NutritionCategoriesController(tHerdDBContext db)
		{
			_db = db;
		}

		public async Task<IActionResult> Index()
		{
			return View(new NutritionCategoriesVM
			{
				FoodCategories = await _db.CntFoodCategories.AsNoTracking()
					.OrderBy(c => c.CategoryId)
					.Select(c => new NutritionCategoryRowVM { Id = c.CategoryId, Name = c.CategoryName, UsedCount = c.CntSamples.Count })
					.Take(MaxRows)
					.ToListAsync(),
				AnalyteCategories = await _db.CntAnalyteCategories.AsNoTracking()
					.OrderBy(c => c.AnalyteCategoryId)
					.Select(c => new NutritionCategoryRowVM { Id = c.AnalyteCategoryId, Name = c.CategoryName, UsedCount = c.CntAnalytes.Count })
					.Take(MaxRows)
					.ToListAsync()
			});
		}

		/// <summary>id 是 0 代表新增，否則改名</summary>
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(string type, int id, string? name)
		{
			name = (name ?? "").Trim();
			// 欄位長度：食品分類 100、營養素分類 50
			var maxLength = type == Food ? 100 : 50;
			if (type is not (Food or Analyte)) return BadRequest();
			if (name.Length == 0) return Back("請輸入分類名稱");
			if (name.Length > maxLength) return Back($"分類名稱最多 {maxLength} 字");

			var duplicated = type == Food
				? await _db.CntFoodCategories.AnyAsync(c => c.CategoryName == name && c.CategoryId != id)
				: await _db.CntAnalyteCategories.AnyAsync(c => c.CategoryName == name && c.AnalyteCategoryId != id);
			if (duplicated) return Back($"已經有「{name}」這個分類");

			if (type == Food)
			{
				var row = id == 0 ? _db.CntFoodCategories.Add(new CntFoodCategory()).Entity : await _db.CntFoodCategories.FindAsync(id);
				if (row == null) return NotFound();
				row.CategoryName = name;
			}
			else
			{
				var row = id == 0 ? _db.CntAnalyteCategories.Add(new CntAnalyteCategory()).Entity : await _db.CntAnalyteCategories.FindAsync(id);
				if (row == null) return NotFound();
				row.CategoryName = name;
			}

			try
			{
				await _db.SaveChangesAsync();
			}
			catch (DbUpdateException)
			{
				return Back("儲存失敗，分類名稱可能重複");
			}

			TempData["SuccessMessage"] = id == 0 ? "分類已新增" : "分類已更新";
			return RedirectToAction(nameof(Index));
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete(string type, int id)
		{
			if (type == Food)
			{
				var row = await _db.CntFoodCategories.FindAsync(id);
				if (row == null) return NotFound();
				if (await _db.CntSamples.AnyAsync(s => s.CategoryId == id)) return Back("還有食材使用這個分類，不能刪除");
				_db.CntFoodCategories.Remove(row);
			}
			else if (type == Analyte)
			{
				var row = await _db.CntAnalyteCategories.FindAsync(id);
				if (row == null) return NotFound();
				if (await _db.CntAnalytes.AnyAsync(a => a.AnalyteCategoryId == id)) return Back("還有營養素使用這個分類，不能刪除");
				_db.CntAnalyteCategories.Remove(row);
			}
			else
			{
				return BadRequest();
			}

			try
			{
				await _db.SaveChangesAsync();
			}
			catch (DbUpdateException)
			{
				return Back("刪除失敗，這個分類可能剛剛被使用了");
			}

			TempData["SuccessMessage"] = "分類已刪除";
			return RedirectToAction(nameof(Index));
		}

		private RedirectToActionResult Back(string error)
		{
			TempData["ErrorMessage"] = error;
			return RedirectToAction(nameof(Index));
		}
	}
}
