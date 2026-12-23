using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.CNT;

namespace tHerdBackend.SharedApi.Controllers.Module.CNT
{
	/// <summary>前台食材營養資料</summary>
	[ApiController]
	[Route("api/cnt/nutrition")]
	public class NutritionController : ControllerBase
	{
		private readonly NutritionService _nutrition;

		public NutritionController(NutritionService nutrition) => _nutrition = nutrition;

		[HttpGet("categories")]
		public async Task<ApiResponse<List<FoodCategoryDto>>> GetCategories(CancellationToken ct)
			=> ApiResponse<List<FoodCategoryDto>>.Ok(await _nutrition.GetCategoriesAsync(ct));

		[HttpGet("analytes")]
		public async Task<ApiResponse<List<AnalyteDto>>> GetAnalytes(CancellationToken ct)
			=> ApiResponse<List<AnalyteDto>>.Ok(await _nutrition.GetAnalytesAsync(ct));

		[HttpGet("foods")]
		public async Task<ApiResponse<PagedResult<FoodListItemDto>>> Search([FromQuery] FoodQuery query, CancellationToken ct)
			=> ApiResponse<PagedResult<FoodListItemDto>>.Ok(await _nutrition.SearchAsync(query, ct));

		[HttpGet("foods/{id:int}")]
		public async Task<IActionResult> Find(int id, CancellationToken ct)
			=> await _nutrition.FindAsync(id, ct) is { } food
				? Ok(ApiResponse<FoodDetailDto>.Ok(food))
				: NotFound(ApiResponse<FoodDetailDto>.Fail("找不到這種食材"));

		/// <param name="sampleIds">要比較的食材編號，可以重複帶這個參數</param>
		/// <param name="analyteIds">要比較的營養素編號，可以重複帶這個參數</param>
		[HttpGet("compare")]
		public async Task<ApiResponse<FoodComparisonDto>> Compare([FromQuery] int[] sampleIds, [FromQuery] int[] analyteIds, CancellationToken ct)
			=> ApiResponse<FoodComparisonDto>.Ok(await _nutrition.CompareAsync(sampleIds, analyteIds, ct));
	}
}
