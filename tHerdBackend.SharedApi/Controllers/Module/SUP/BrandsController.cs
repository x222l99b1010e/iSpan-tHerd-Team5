using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.DTOs.SUP.Brand;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.SUP;

namespace tHerdBackend.SharedApi.Controllers.Module.SUP
{
	/// <summary>前台品牌：精選、熱門、A–Z 清單、品牌頁與收藏。不用登入也能看，版面的編輯只在後台</summary>
	[ApiController]
	[Route("api/sup/brands")]
	public class BrandsController : ControllerBase
	{
		private const int MaxTop = 20;

		private readonly IBrandCatalogRepository _brands;
		private readonly BrandPageService _pages;
		private readonly ICurrentUserService _current;

		public BrandsController(IBrandCatalogRepository brands, BrandPageService pages, ICurrentUserService current)
		{
			_brands = brands;
			_pages = pages;
			_current = current;
		}

		[HttpGet("featured")]
		public async Task<ApiResponse<List<BrandCardDto>>> GetFeatured(CancellationToken ct)
			=> ApiResponse<List<BrandCardDto>>.Ok(await _brands.GetFeaturedAsync(ct));

		[HttpGet("top-sales")]
		public async Task<ApiResponse<List<BrandCardDto>>> GetTopSelling([FromQuery] int top = 10, CancellationToken ct = default)
			=> ApiResponse<List<BrandCardDto>>.Ok(await _brands.GetTopSellingAsync(Math.Clamp(top, 1, MaxTop), ct));

		[HttpGet("grouped")]
		public async Task<ApiResponse<List<BrandGroupDto>>> GetGroups(CancellationToken ct)
			=> ApiResponse<List<BrandGroupDto>>.Ok(await _brands.GetGroupsAsync(ct));

		[HttpGet("{brandId:int}")]
		public async Task<IActionResult> GetPage(int brandId, CancellationToken ct)
			=> await _pages.GetAsync(brandId, ct) is { } page
				? Ok(ApiResponse<BrandPageDto>.Ok(page))
				: NotFound(ApiResponse<BrandPageDto>.Fail("找不到這個品牌，可能已經停用"));

		/// <summary>目前這位會員收藏的品牌編號</summary>
		[HttpGet("favorites")]
		[Authorize]
		public async Task<ApiResponse<List<int>>> GetFavorites(CancellationToken ct)
			=> ApiResponse<List<int>>.Ok(await _pages.GetFavoriteIdsAsync(_current.GetRequiredUserNumberId(), ct));

		[HttpPut("{brandId:int}/favorite")]
		[Authorize]
		public async Task<ApiResponse<object>> SetFavorite(int brandId, [FromBody] SetReactionDto form, CancellationToken ct)
		{
			await _pages.SetFavoriteAsync(brandId, _current.GetRequiredUserNumberId(), form.On, ct);
			return ApiResponse<object>.Ok(null!, form.On ? "已收藏品牌" : "已取消收藏");
		}
	}
}
