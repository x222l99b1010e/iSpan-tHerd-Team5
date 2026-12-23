using Microsoft.AspNetCore.Mvc;
using System.Threading;
using System.Threading.Tasks;
using tHerdBackend.Core.Interfaces.Nutrition;
using tHerdBackend.Services.CNT;

namespace tHerdBackend.SharedApi.Controllers.Module.CNT
{
	/// <summary>
	/// 營養分析 API
	/// 路徑：/api/cnt/nutrition/...
	/// 支援：列表、詳細查詢
	/// </summary>
	[Route("api/cnt/nutrition")]
	[ApiController]
	public class NutritionController : ControllerBase
	{
		/// <summary>搜尋關鍵字最多取幾個字</summary>
		private const int MaxKeywordLength = 100;

		private readonly INutritionService _nutritionService;
		private readonly ILogger<NutritionController> _logger;

		public NutritionController(INutritionService nutritionService, ILogger<NutritionController> logger)
		{
			_nutritionService = nutritionService;
			_logger = logger;
		}

		private static string? CleanKeyword(string? keyword)
		{
			keyword = keyword?.Trim();
			if (keyword != null && keyword.Length > MaxKeywordLength)
				keyword = keyword[..MaxKeywordLength];
			return keyword;
		}

		// =========================================================================
		// GET: /api/cnt/nutrition/list
		// 參數：keyword, categoryId, sort, page, pageSize, all
		// 回傳：{ items, total, page, pageSize }
		// =========================================================================
		[HttpGet("list")]
		public async Task<IActionResult> GetList(
			[FromQuery] string? keyword,
			[FromQuery] int? categoryId,
			[FromQuery] string? sort,
			[FromQuery] int page = 1,
			[FromQuery] int pageSize = 12,
			[FromQuery] bool all = false,             // 一次回傳全部（給前端下拉）
			CancellationToken ct = default)
		{
			try
			{
				keyword = CleanKeyword(keyword);
				if (sort != null && sort.Length > 40) sort = sort[..40];
				page = Math.Clamp(page, 1, 10_000);
				pageSize = pageSize is < 1 or > 100 ? 12 : pageSize;

				// 一次回傳全部（給前端下拉）
				if (all)
				{
					var allItems = await _nutritionService.GetAllSamplesAsync(keyword, categoryId, sort, ct);
					return Ok(new { items = allItems, total = allItems.Count });
				}

				var (items, total) = await _nutritionService.GetSampleListAsync(
					keyword, categoryId, sort, page, pageSize, ct);

				return Ok(new { items, total, page, pageSize });
			}
			catch (OperationCanceledException)
			{
				throw;
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "營養食材列表查詢失敗");
				return StatusCode(500, new { error = "伺服器內部錯誤" });
			}
		}


		// =========================================================================
		// GET: /api/cnt/nutrition/{id}
		// 取得單一食材完整營養資料
		// 回傳：{ sample, nutrients }
		// =========================================================================
		[HttpGet("{id:int}")]
		public async Task<IActionResult> GetDetail(int id, CancellationToken ct = default)
		{
			var dto = await _nutritionService.GetSampleDetailAsync(id, ct);
			if (dto == null)
			{
				return NotFound(new { message = "找不到這個食材" });
			}

			return Ok(new
			{
				sample = new
				{
					dto.SampleId,
					dto.SampleName,
					dto.CategoryName,
					dto.Description
				},
				nutrients = dto.Nutrients
			});
		}

		/// <summary>
		/// 取得食物分類清單（for 前端下拉）
		/// </summary>
		[HttpGet("foodcategories")]
		public async Task<IActionResult> GetFoodCategories(CancellationToken ct)
		{
			var data = await _nutritionService.GetFoodCategoriesAsync(ct);
			return Ok(data); // [{ id, name }, ...]
		}

		[HttpGet("compare")]
		public async Task<IActionResult> Compare([FromQuery] string sampleIds, [FromQuery] string analyteIds, CancellationToken ct)
		{
			try
			{
				if (string.IsNullOrWhiteSpace(sampleIds) || string.IsNullOrWhiteSpace(analyteIds))
					return BadRequest(new { error = "必須提供 sampleIds 與 analyteIds。" });

				// 編號字串不會超過幾十個字；過長的直接拒絕，不拿去切字串
				if (sampleIds.Length > 200 || analyteIds.Length > 500)
					return BadRequest(new { error = "食材或營養素選太多了。" });

				var result = await _nutritionService.CompareAsync(sampleIds, analyteIds, ct);
				return Ok(result);
			}
			catch (ArgumentException ex)
			{
				// Service 檢查輸入時丟出的錯誤（例如「食材數量必須介於 2 至 6 之間」），訊息是寫給使用者看的
				return BadRequest(new { error = ex.Message });
			}
			catch (OperationCanceledException)
			{
				throw;
			}
			catch (Exception ex)
			{
				// 其他未預期錯誤：只記 log，回固定訊息
				_logger.LogError(ex, "營養素比較查詢失敗");
				return StatusCode(500, new { error = "伺服器內部錯誤" });
			}
		}


		[HttpGet("analytes")]
		public async Task<IActionResult> GetAnalytes([FromQuery] bool isPopular = false, CancellationToken ct = default)
		{
			try
			{
				var list = await _nutritionService.GetAnalyteListAsync(isPopular, ct);
				return Ok(new { items = list });
			}
			catch (OperationCanceledException)
			{
				throw;
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "載入營養素清單失敗");
				return StatusCode(500, new { error = "載入營養素清單失敗" });
			}
		}


	}
}
