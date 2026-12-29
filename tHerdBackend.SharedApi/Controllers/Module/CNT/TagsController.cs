using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.CNT;
using tHerdBackend.Services.PROD;

namespace tHerdBackend.SharedApi.Controllers.Module.CNT
{
	/// <summary>前台標籤頁：標籤名稱與掛了這個標籤的商品</summary>
	[ApiController]
	[Route("api/cnt/tags/{tagId:int}")]
	public class TagsController : ControllerBase
	{
		[HttpGet]
		public async Task<IActionResult> GetTag(int tagId, [FromServices] ArticleService articles, CancellationToken ct)
			=> await articles.FindTagAsync(tagId, ct) is { } tag ? Ok(ApiResponse<TagInfoDto>.Ok(tag)) : NotFound(ApiResponse<TagInfoDto>.Fail("這個標籤不存在或已經停用"));

		[HttpGet("products")]
		public async Task<ApiResponse<PagedResult<ProductCardDto>>> GetProducts(int tagId, [FromServices] ProductCatalogService catalog,
			[FromQuery] int page = 1, [FromQuery] int pageSize = 24, [FromQuery] string? sortBy = null, [FromQuery] bool sortDesc = false, CancellationToken ct = default)
		{
			var query = new ProductSearchDto { PageIndex = page, PageSize = pageSize, SortBy = sortBy, SortDesc = sortDesc };
			return ApiResponse<PagedResult<ProductCardDto>>.Ok(await catalog.SearchAsync(query, new ProductScope(TagId: tagId), ct));
		}
	}
}
