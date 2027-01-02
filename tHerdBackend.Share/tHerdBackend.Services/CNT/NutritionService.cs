using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.CNT
{
	/// <summary>前台的食材營養資料</summary>
	public class NutritionService
	{
		public const int MinCompareFoods = 2;
		public const int MaxCompareFoods = 8;
		public const int MaxCompareAnalytes = 16;
		private const int MaxPageSize = 100;
		private const int MaxKeywordLength = 100;

		private readonly tHerdDBContext _db;

		public NutritionService(tHerdDBContext db) => _db = db;

		public Task<List<FoodCategoryDto>> GetCategoriesAsync(CancellationToken ct = default)
			=> _db.CntFoodCategories.AsNoTracking().OrderBy(c => c.CategoryId)
				.Select(c => new FoodCategoryDto { Id = c.CategoryId, Name = c.CategoryName }).ToListAsync(ct);

		/// <summary>營養素清單，不含任何食材都沒有數值的</summary>
		public async Task<List<AnalyteDto>> GetAnalytesAsync(CancellationToken ct = default)
		{
			var analytes = await _db.CntAnalytes.AsNoTracking()
				.Where(a => a.CntMeasurements.Any(m => m.ValuePer100g != null))
				.OrderBy(a => a.AnalyteCategoryId).ThenBy(a => a.AnalyteName)
				.Select(a => new AnalyteDto { AnalyteId = a.AnalyteId, Name = a.AnalyteName, Category = a.AnalyteCategory.CategoryName, Unit = a.DefaultUnit, IsCommon = a.IsPopular })
				.ToListAsync(ct);
			foreach (var analyte in analytes) analyte.Unit = ShownUnit(analyte.Unit);
			return analytes;
		}

		public async Task<PagedResult<FoodListItemDto>> SearchAsync(FoodQuery query, CancellationToken ct = default)
		{
			var pageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);
			var keyword = query.Keyword?.Trim() ?? "";
			if (keyword.Length > MaxKeywordLength) keyword = keyword[..MaxKeywordLength];

			var foods = _db.CntSamples.AsNoTracking();
			if (keyword != "") foods = foods.Where(s => s.SampleName.Contains(keyword) || s.SampleNameEn.Contains(keyword) || s.AliasName.Contains(keyword));
			if (query.CategoryId is { } category) foods = foods.Where(s => s.CategoryId == category);

			var total = await foods.CountAsync(ct);
			var page = Paging.Clamp(query.Page, total, pageSize);
			var analyteId = query.AnalyteId;
			var sorted = query.Sort switch
			{
				_ when analyteId != null => foods.OrderByDescending(s => s.CntMeasurements.Where(m => m.AnalyteId == analyteId)
					// 換成同一個單位再比；沒有填單位的用營養素的預設單位
					.Max(m => m.ValuePer100g * ((m.Unit == null || m.Unit == "" ? m.Analyte.DefaultUnit : m.Unit) == "g" ? 1_000_000m
						: (m.Unit == null || m.Unit == "" ? m.Analyte.DefaultUnit : m.Unit) == "mg" ? 1_000m : 1m))).ThenBy(s => s.SampleName),
				"category" => foods.OrderBy(s => s.CategoryId).ThenBy(s => s.SampleName),
				"match" when keyword != "" => foods.OrderByDescending(s => s.SampleName == keyword).ThenByDescending(s => s.SampleName.StartsWith(keyword)).ThenBy(s => s.SampleName),
				_ => foods.OrderBy(s => s.SampleName)
			};
			var items = await sorted.ThenBy(s => s.SampleId)
				.Skip((page - 1) * pageSize).Take(pageSize)
				.Select(s => new FoodListItemDto
				{
					SampleId = s.SampleId,
					Name = s.SampleName,
					NameEn = s.SampleNameEn,
					AliasName = s.AliasName,
					CategoryName = s.Category.CategoryName
				}).ToListAsync(ct);
			if (analyteId is { } sortedBy)
			{
				var amounts = await AmountsAsync(items.Select(i => i.SampleId).ToList(), [sortedBy], ct);
				foreach (var item in items) item.NutrientValue = amounts.GetValueOrDefault((item.SampleId, sortedBy));
			}
			foreach (var item in items)
			{
				item.NameEn = NullIfBlank(item.NameEn);
				item.AliasName = NullIfBlank(item.AliasName);
			}
			return new(items, total, page, pageSize);
		}

		// 前台的圖表與標籤要特別處理的營養素，用編號認，後台改名稱不受影響
		private const int EnergyId = 1177;
		private static readonly int[] BulkIds = [1147, 1136];

		public async Task<FoodDetailDto?> FindAsync(int sampleId, CancellationToken ct = default)
		{
			var food = await _db.CntSamples.AsNoTracking().Where(s => s.SampleId == sampleId).Select(s => new FoodDetailDto
			{
				SampleId = s.SampleId,
				Name = s.SampleName,
				NameEn = s.SampleNameEn,
				AliasName = s.AliasName,
				CategoryName = s.Category.CategoryName,
				Description = s.ContentDesc,
				Nutrients = s.CntMeasurements
					.OrderBy(m => m.Analyte.AnalyteCategoryId).ThenBy(m => m.Analyte.AnalyteName)
					.Select(m => new FoodNutrientDto
					{
						AnalyteId = m.AnalyteId,
						Name = m.Analyte.AnalyteName,
						Category = m.Analyte.AnalyteCategory.CategoryName,
						Unit = m.Unit == null || m.Unit.Trim() == "" ? m.Analyte.DefaultUnit : m.Unit,
						Value = m.ValuePer100g
					}).ToList()
			}).FirstOrDefaultAsync(ct);
			if (food == null) return null;

			food.NameEn = NullIfBlank(food.NameEn);
			food.AliasName = NullIfBlank(food.AliasName);
			food.Description = NullIfBlank(food.Description);
			foreach (var nutrient in food.Nutrients)
			{
				nutrient.Unit = ShownUnit(nutrient.Unit);
				nutrient.IsEnergy = nutrient.AnalyteId == EnergyId;
				nutrient.IsBulk = BulkIds.Contains(nutrient.AnalyteId);
			}
			return food;
		}

		/// <summary>比較幾種食材，順序照傳進來的編號；不存在的編號會略過</summary>
		public async Task<FoodComparisonDto> CompareAsync(IEnumerable<int> sampleIds, IEnumerable<int> analyteIds, CancellationToken ct = default)
		{
			var foodIds = sampleIds.Distinct().ToList();
			var nutrientIds = analyteIds.Distinct().ToList();
			if (foodIds.Count is < MinCompareFoods or > MaxCompareFoods) throw new UserFacingException($"請選 {MinCompareFoods} 到 {MaxCompareFoods} 種食材");
			if (nutrientIds.Count is < 1 or > MaxCompareAnalytes) throw new UserFacingException($"請選 1 到 {MaxCompareAnalytes} 種營養素");

			var names = await _db.CntSamples.AsNoTracking().Where(s => foodIds.Contains(s.SampleId))
				.ToDictionaryAsync(s => s.SampleId, s => s.SampleName, ct);
			var foods = foodIds.Where(names.ContainsKey).ToList();
			if (foods.Count < MinCompareFoods) throw new UserFacingException("選的食材已經不在資料庫裡，請重新選擇");

			var analytes = await _db.CntAnalytes.AsNoTracking().Where(a => nutrientIds.Contains(a.AnalyteId))
				.OrderBy(a => a.AnalyteCategoryId).ThenBy(a => a.AnalyteName)
				.Select(a => new ComparedAnalyteDto { AnalyteId = a.AnalyteId, Name = a.AnalyteName, Category = a.AnalyteCategory.CategoryName, Unit = a.DefaultUnit, IsCommon = a.IsPopular })
				.ToListAsync(ct);
			var values = await AmountsAsync(foods, nutrientIds, ct);

			foreach (var analyte in analytes)
			{
				analyte.Unit = ShownUnit(analyte.Unit);
				analyte.Values = foods.Select(id => values.GetValueOrDefault((id, analyte.AnalyteId))).ToList();
			}
			return new()
			{
				Foods = foods.Select(id => new ComparedFoodDto { SampleId = id, Name = names[id] }).ToList(),
				Analytes = analytes
			};
		}

		/// <summary>這些食材每 100 公克的含量，換算成營養素的預設單位</summary>
		private async Task<Dictionary<(int SampleId, int AnalyteId), decimal?>> AmountsAsync(List<int> sampleIds, List<int> analyteIds, CancellationToken ct)
		{
			var measurements = await _db.CntMeasurements.AsNoTracking()
				.Where(m => sampleIds.Contains(m.SampleId) && analyteIds.Contains(m.AnalyteId) && m.ValuePer100g != null)
				.Select(m => new { m.SampleId, m.AnalyteId, m.ValuePer100g, m.Unit, m.Analyte.DefaultUnit })
				.ToListAsync(ct);
			return measurements.GroupBy(m => (m.SampleId, m.AnalyteId)).ToDictionary(g => g.Key,
				g => g.Max(m => string.IsNullOrWhiteSpace(m.Unit) ? m.ValuePer100g : NutrientUnits.Convert(m.ValuePer100g, m.Unit, m.DefaultUnit)));
		}

		private static string? NullIfBlank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

		// 資料庫存的是 ug、I.U.，畫面用正式的寫法
		private static string? ShownUnit(string? unit) => NutrientUnits.Canonical(unit) switch { "" => null, "ug" => "µg", "I.U." => "IU", var other => other };
	}
}
