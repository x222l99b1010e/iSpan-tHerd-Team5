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
	/// <summary>營養分析管理：食材與它的營養數值</summary>
	[Area("CNT")]
	public class NutritionsController : Controller
	{
		private const string ListName = "Nutritions";
		private const int MaxKeywordLength = 100;
		private const int MaxPageSize = 100;
		private const int MaxPageNumber = 100_000;

		// 營養數值欄位是 decimal(18,6)
		private const decimal MaxValue = 999_999_999_999m;
		private const int ValueDecimals = 6;
		// 一次最多存幾筆數值；遠大於營養素的總數
		private const int MaxValuesPerSave = 500;

		// 別人同時刪掉或改掉同一筆資料時的訊息
		private const string ConflictMessage = "儲存失敗，資料可能剛剛被別人修改或刪除，請重新整理頁面";

		private readonly tHerdDBContext _db;
		private readonly ICurrentUser _currentUser;

		public NutritionsController(tHerdDBContext db, ICurrentUser currentUser)
		{
			_db = db;
			_currentUser = currentUser;
		}

		public IActionResult Index(string? keyword, int? categoryId, int? dataTypeId, int? page, int pageSize = 10,
			string sortField = "IntegrationCode", string sortOrder = "asc")
		{
			pageSize = pageSize is > 0 and <= MaxPageSize ? pageSize : 10;
			var pageNumber = Math.Clamp(page ?? 1, 1, MaxPageNumber);
			keyword = (keyword ?? "").Trim();
			if (keyword.Length > MaxKeywordLength) keyword = keyword[..MaxKeywordLength];

			var query = _db.CntSamples.AsNoTracking();
			if (keyword.Length > 0)
			{
				query = query.Where(s => s.SampleName.Contains(keyword)
					|| s.AliasName.Contains(keyword)
					|| s.SampleNameEn.Contains(keyword)
					|| s.IntegrationCode.Contains(keyword));
			}
			if (categoryId.HasValue) query = query.Where(s => s.CategoryId == categoryId.Value);
			if (dataTypeId.HasValue) query = query.Where(s => s.DataTypeId == dataTypeId.Value);

			var asc = sortOrder == "asc";
			IOrderedQueryable<CntSample> ordered = sortField switch
			{
				"SampleName" => asc ? query.OrderBy(s => s.SampleName) : query.OrderByDescending(s => s.SampleName),
				"Category" => asc ? query.OrderBy(s => s.Category.CategoryName) : query.OrderByDescending(s => s.Category.CategoryName),
				"Updated" => asc
					? query.OrderBy(s => s.RevisedDate ?? s.CreatedDate)
					: query.OrderByDescending(s => s.RevisedDate ?? s.CreatedDate),
				_ => asc ? query.OrderBy(s => s.IntegrationCode) : query.OrderByDescending(s => s.IntegrationCode)
			};

			var items = ordered
				.ThenByDescending(s => s.SampleId)
				.Select(s => new NutritionRowVM
				{
					SampleId = s.SampleId,
					IntegrationCode = s.IntegrationCode,
					SampleName = s.SampleName,
					AliasName = s.AliasName,
					CategoryName = s.Category.CategoryName,
					DataTypeName = s.DataType.TypeName,
					FilledCount = s.CntMeasurements.Count(m => m.ValuePer100g != null),
					MeasurementCount = s.CntMeasurements.Count,
					UpdatedDate = s.RevisedDate ?? s.CreatedDate
				})
				.ToPagedList(pageNumber, pageSize);

			// 頁碼超出範圍（例如刪掉最後一頁的最後一筆）→ 改到最後一頁
			if (items.PageCount > 0 && pageNumber > items.PageCount)
				return Redirect(ListQuery.Page(HttpContext, items.PageCount));

			ListReturnUrl.Remember(HttpContext, ListName);
			return View(new NutritionIndexVM
			{
				Items = items,
				Keyword = keyword,
				CategoryId = categoryId,
				DataTypeId = dataTypeId,
				SortField = sortField,
				SortOrder = sortOrder,
				Categories = CategoryOptions(),
				DataTypes = DataTypeOptions()
			});
		}

		public async Task<IActionResult> Details(int id)
		{
			var vm = await LoadDetailAsync(id);
			return vm == null ? NotFound() : View(vm);
		}

		public IActionResult Create()
		{
			return View(FillOptions(new NutritionSampleFormVM()));
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Create([Bind(Prefix = "Input")] NutritionSampleInput input)
		{
			await ValidateSampleAsync(input, isNew: true);
			if (!ModelState.IsValid)
				return View(FillOptions(new NutritionSampleFormVM { Input = input }));

			var sample = new CntSample
			{
				IntegrationCode = input.IntegrationCode,
				Creator = _currentUser.UserNumberId,
				CreatedDate = TaiwanTime.Now
			};
			Apply(input, sample);
			_db.CntSamples.Add(sample);

			try
			{
				await _db.SaveChangesAsync();
			}
			catch (DbUpdateException)
			{
				// 兩個人同時用同一個整合編號新增時，唯一索引會擋下後面那一筆
				ModelState.AddModelError("Input.IntegrationCode", "整合編號已被使用");
				return View(FillOptions(new NutritionSampleFormVM { Input = input }));
			}

			TempData["SuccessMessage"] = "食材已新增，接著可以加入營養數值";
			return RedirectToAction(nameof(Edit), new { id = sample.SampleId });
		}

		public async Task<IActionResult> Edit(int id)
		{
			var vm = await LoadEditAsync(id);
			return vm == null ? NotFound() : View(vm);
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Edit(int id, [Bind(Prefix = "Input")] NutritionSampleInput input)
		{
			var sample = await _db.CntSamples.FirstOrDefaultAsync(s => s.SampleId == id);
			if (sample == null) return NotFound();

			// 整合編號是來源資料的識別碼，建立後不能改
			input.SampleId = id;
			input.IntegrationCode = sample.IntegrationCode;
			ModelState.Remove("Input.IntegrationCode");

			await ValidateSampleAsync(input, isNew: false);
			if (!ModelState.IsValid)
			{
				var vm = await LoadEditAsync(id);
				if (vm == null) return NotFound();
				vm.Input = input;
				return View(vm);
			}

			Apply(input, sample);
			if (_db.Entry(sample).Properties.Any(p => p.IsModified)) Touch(sample);
			if (!await TrySaveAsync())
			{
				TempData["ErrorMessage"] = ConflictMessage;
				return RedirectToAction(nameof(Edit), new { id });
			}

			TempData["SuccessMessage"] = "基本資料已更新";
			return RedirectToAction(nameof(Edit), new { id });
		}

		// ===== 營養數值（編輯頁的 AJAX） =====

		/// <summary>一次存多筆修改過的數值；任何一筆不合格就整批不存</summary>
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> SaveValues(int id, [FromBody] List<NutritionValueInput>? values)
		{
			if (values == null || !ModelState.IsValid) return Fail("輸入的格式不正確");
			if (values.Count == 0) return Fail("沒有要儲存的修改");
			if (values.Count > MaxValuesPerSave) return Fail($"一次最多儲存 {MaxValuesPerSave} 筆");

			var byId = new Dictionary<long, NutritionValueInput>();
			foreach (var value in values)
			{
				if (value == null) return Fail("輸入的格式不正確");
				var error = CheckValue(value);
				if (error != null) return Fail(error);
				byId[value.MeasurementId] = value;
			}

			var sample = await _db.CntSamples.FirstOrDefaultAsync(s => s.SampleId == id);
			if (sample == null) return NotFound(new { ok = false, message = "找不到這個食材" });

			// 一個食材的數值最多一百多筆，整批讀出再對應
			var rows = await _db.CntMeasurements.Where(m => m.SampleId == id).ToDictionaryAsync(m => m.MeasurementId);
			if (byId.Keys.Any(key => !rows.ContainsKey(key)))
				return Fail("有些數值已經不存在，請重新整理頁面");

			var userId = _currentUser.UserNumberId;
			var now = TaiwanTime.Now;
			var changed = 0;
			foreach (var (measurementId, value) in byId)
			{
				var row = rows[measurementId];
				Apply(value, row);
				if (_db.Entry(row).Properties.All(p => !p.IsModified)) continue;
				row.Reviser = userId;
				row.RevisedDate = now;
				changed++;
			}

			if (changed > 0)
			{
				Touch(sample);
				if (!await TrySaveAsync()) return Fail(ConflictMessage);
			}
			return Json(new { ok = true, changed });
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> AddValue(int id, [FromBody] NutritionValueInput? value)
		{
			if (value == null || !ModelState.IsValid) return Fail("輸入的格式不正確");
			var error = CheckValue(value);
			if (error != null) return Fail(error);

			var sample = await _db.CntSamples.FirstOrDefaultAsync(s => s.SampleId == id);
			if (sample == null) return NotFound(new { ok = false, message = "找不到這個食材" });

			var analyte = await _db.CntAnalytes.AsNoTracking()
				.Where(a => a.AnalyteId == value.AnalyteId)
				.Select(a => new { a.DefaultUnit })
				.FirstOrDefaultAsync();
			if (analyte == null) return Fail("請選擇營養素");
			if (await _db.CntMeasurements.AnyAsync(m => m.SampleId == id && m.AnalyteId == value.AnalyteId))
				return Fail("這個食材已經有這個營養素");

			var row = new CntMeasurement
			{
				SampleId = id,
				AnalyteId = value.AnalyteId,
				Unit = analyte.DefaultUnit,
				Creator = _currentUser.UserNumberId,
				CreatedDate = TaiwanTime.Now
			};
			Apply(value, row);
			_db.CntMeasurements.Add(row);
			Touch(sample);

			try
			{
				await _db.SaveChangesAsync();
			}
			catch (DbUpdateException)
			{
				return Fail("新增失敗，這個營養素可能剛剛已經加入，請重新整理頁面");
			}
			return Json(new { ok = true });
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> DeleteValue(int id, long measurementId)
		{
			var row = await _db.CntMeasurements
				.FirstOrDefaultAsync(m => m.MeasurementId == measurementId && m.SampleId == id);
			if (row == null) return NotFound(new { ok = false, message = "找不到這筆數值" });

			var sample = await _db.CntSamples.FirstAsync(s => s.SampleId == id);
			_db.CntMeasurements.Remove(row);
			Touch(sample);
			if (!await TrySaveAsync()) return Fail(ConflictMessage);
			return Json(new { ok = true });
		}

		// ===== 刪除食材 =====

		public async Task<IActionResult> Delete(int id)
		{
			var vm = await LoadDetailAsync(id);
			return vm == null ? NotFound() : View(vm);
		}

		[HttpPost, ActionName("Delete")]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> DeleteConfirmed(int id)
		{
			var sample = await _db.CntSamples
				.Include(s => s.CntMeasurements)
				.FirstOrDefaultAsync(s => s.SampleId == id);
			if (sample == null) return NotFound();

			// 資料庫沒有設定連動刪除，數值要一起移除；同一次 SaveChanges 是同一個交易
			_db.CntMeasurements.RemoveRange(sample.CntMeasurements);
			_db.CntSamples.Remove(sample);
			if (!await TrySaveAsync())
			{
				TempData["ErrorMessage"] = "刪除失敗，資料可能剛剛被別人修改，請再試一次";
				return RedirectToAction(nameof(Delete), new { id });
			}

			TempData["SuccessMessage"] = "食材已刪除";
			return Redirect(ListReturnUrl.Build(HttpContext, Url, ListName));
		}

		// ===== 共用 =====

		private JsonResult Fail(string message) => Json(new { ok = false, message });

		private async Task<bool> TrySaveAsync()
		{
			try
			{
				await _db.SaveChangesAsync();
				return true;
			}
			catch (DbUpdateException)
			{
				return false;
			}
		}

		private List<SelectListItem> CategoryOptions() => _db.CntFoodCategories.AsNoTracking()
			.OrderBy(c => c.CategoryId)
			.Select(c => new SelectListItem(c.CategoryName, c.CategoryId.ToString()))
			.ToList();

		private List<SelectListItem> DataTypeOptions() => _db.CntDataTypes.AsNoTracking()
			.OrderBy(t => t.DataTypeId)
			.Select(t => new SelectListItem(t.TypeName, t.DataTypeId.ToString()))
			.ToList();

		private T FillOptions<T>(T vm) where T : NutritionSampleFormVM
		{
			vm.Categories = CategoryOptions();
			vm.DataTypes = DataTypeOptions();
			return vm;
		}

		private async Task ValidateSampleAsync(NutritionSampleInput input, bool isNew)
		{
			input.IntegrationCode = (input.IntegrationCode ?? "").Trim();
			input.SampleName = (input.SampleName ?? "").Trim();

			if (input.CategoryId.HasValue && !await _db.CntFoodCategories.AnyAsync(c => c.CategoryId == input.CategoryId))
				ModelState.AddModelError("Input.CategoryId", "食品分類不存在");
			if (input.DataTypeId.HasValue && !await _db.CntDataTypes.AnyAsync(t => t.DataTypeId == input.DataTypeId))
				ModelState.AddModelError("Input.DataTypeId", "資料類別不存在");
			if (isNew && input.IntegrationCode.Length > 0
				&& await _db.CntSamples.AnyAsync(s => s.IntegrationCode == input.IntegrationCode))
				ModelState.AddModelError("Input.IntegrationCode", "整合編號已被使用");
		}

		/// <summary>基本資料寫進實體（整合編號只在新增時設定）</summary>
		private static void Apply(NutritionSampleInput input, CntSample sample)
		{
			sample.SampleName = input.SampleName;
			sample.AliasName = Clean(input.AliasName);
			sample.SampleNameEn = Clean(input.SampleNameEn);
			sample.ContentDesc = Clean(input.ContentDesc);
			sample.CategoryId = input.CategoryId!.Value;
			sample.DataTypeId = input.DataTypeId!.Value;
			sample.WasteRate = input.WasteRate.HasValue ? Math.Round(input.WasteRate.Value, 2) : null;
		}

		private static void Apply(NutritionValueInput input, CntMeasurement row)
		{
			row.ValuePer100g = Round(input.ValuePer100g);
			row.SampleCount = input.SampleCount;
			row.StdDev = Round(input.StdDev);
			row.ValuePerServing = Round(input.ValuePerServing);
		}

		private static string? CheckValue(NutritionValueInput value)
		{
			bool OutOfRange(decimal? number) => number < 0 || number > MaxValue;

			if (OutOfRange(value.ValuePer100g) || OutOfRange(value.StdDev) || OutOfRange(value.ValuePerServing))
				return "含量與標準差不能是負數，也不能超過 999,999,999,999";
			if (value.SampleCount < 0)
				return "樣本數不能是負數";
			return null;
		}

		private static decimal? Round(decimal? value) =>
			value.HasValue ? Math.Round(value.Value, ValueDecimals) : null;

		private static string? Clean(string? text) =>
			string.IsNullOrWhiteSpace(text) ? null : text.Trim();

		private void Touch(CntSample sample)
		{
			sample.Reviser = _currentUser.UserNumberId;
			sample.RevisedDate = TaiwanTime.Now;
		}

		private async Task<List<NutritionGroupVM>> LoadGroupsAsync(int sampleId)
		{
			var rows = await _db.CntMeasurements.AsNoTracking()
				.Where(m => m.SampleId == sampleId)
				.OrderBy(m => m.Analyte.AnalyteCategoryId)
				.ThenBy(m => m.AnalyteId)
				.Select(m => new
				{
					m.Analyte.AnalyteCategory.CategoryName,
					Value = new NutritionValueVM
					{
						MeasurementId = m.MeasurementId,
						AnalyteName = m.Analyte.AnalyteName,
						Unit = m.Unit ?? m.Analyte.DefaultUnit,
						ValuePer100g = m.ValuePer100g,
						SampleCount = m.SampleCount,
						StdDev = m.StdDev,
						ValuePerServing = m.ValuePerServing
					}
				})
				.ToListAsync();

			return rows
				.GroupBy(r => r.CategoryName)
				.Select(g => new NutritionGroupVM { CategoryName = g.Key, Rows = g.Select(r => r.Value).ToList() })
				.ToList();
		}

		/// <summary>同一食材的營養素共用一個單位重量；匯入資料用「0.0克」代表沒有資料</summary>
		private Task<string?> LoadUnitWeightAsync(int sampleId) =>
			_db.CntMeasurements.AsNoTracking()
				.Where(m => m.SampleId == sampleId && m.ServingWeightTxt != null && m.ServingWeightTxt != "0.0克")
				.OrderBy(m => m.MeasurementId)
				.Select(m => m.ServingWeightTxt)
				.FirstOrDefaultAsync();

		private async Task<NutritionDetailVM?> LoadDetailAsync(int id)
		{
			var sample = await _db.CntSamples.AsNoTracking()
				.Include(s => s.Category)
				.Include(s => s.DataType)
				.FirstOrDefaultAsync(s => s.SampleId == id);
			if (sample == null) return null;

			return new NutritionDetailVM
			{
				Sample = ToInput(sample),
				CategoryName = sample.Category.CategoryName,
				DataTypeName = sample.DataType.TypeName,
				Groups = await LoadGroupsAsync(id),
				UnitWeight = await LoadUnitWeightAsync(id)
			};
		}

		private async Task<NutritionEditVM?> LoadEditAsync(int id)
		{
			var sample = await _db.CntSamples.AsNoTracking().FirstOrDefaultAsync(s => s.SampleId == id);
			if (sample == null) return null;

			var missing = await _db.CntAnalytes.AsNoTracking()
				.Where(a => !a.CntMeasurements.Any(m => m.SampleId == id))
				.OrderBy(a => a.AnalyteCategoryId)
				.ThenBy(a => a.AnalyteId)
				.Select(a => new NutritionAnalyteOptionVM
				{
					AnalyteId = a.AnalyteId,
					Label = a.AnalyteCategory.CategoryName + "／" + a.AnalyteName
						+ (a.DefaultUnit == null || a.DefaultUnit == "" ? "" : "（" + a.DefaultUnit + "）")
				})
				.ToListAsync();

			return FillOptions(new NutritionEditVM
			{
				Input = ToInput(sample),
				Groups = await LoadGroupsAsync(id),
				MissingAnalytes = missing,
				UnitWeight = await LoadUnitWeightAsync(id)
			});
		}

		private static NutritionSampleInput ToInput(CntSample s) => new()
		{
			SampleId = s.SampleId,
			IntegrationCode = s.IntegrationCode,
			SampleName = s.SampleName,
			AliasName = s.AliasName,
			SampleNameEn = s.SampleNameEn,
			ContentDesc = s.ContentDesc,
			CategoryId = s.CategoryId,
			DataTypeId = s.DataTypeId,
			WasteRate = s.WasteRate
		};
	}
}
