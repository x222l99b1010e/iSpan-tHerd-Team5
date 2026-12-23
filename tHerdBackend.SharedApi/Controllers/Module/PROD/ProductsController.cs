using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.DTOs.PROD.ord;
using tHerdBackend.Core.DTOs.PROD.sup;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.Common;
using tHerdBackend.Services.PROD;
using tHerdBackend.SharedApi.Infrastructure;

namespace tHerdBackend.SharedApi.Controllers.Module.PROD
{
	/// <summary>前台商品：搜尋、商品頁、加入購物車、收藏與按讚、評價。不用登入也能看</summary>
	[ApiController]
	[Route("api/prod/products")]
	public class ProductsController : ControllerBase
	{
		private readonly ProductCatalogService _catalog;
		private readonly IProductCatalogRepository _products;
		private readonly IShoppingCartRepository _cart;
		private readonly ProductReactionService _reactions;
		private readonly ProductReviewService _reviews;
		private readonly ICurrentUserService _current;

		public ProductsController(ProductCatalogService catalog, IProductCatalogRepository products, IShoppingCartRepository cart,
			ProductReactionService reactions, ProductReviewService reviews, ICurrentUserService current)
		{
			_catalog = catalog;
			_products = products;
			_cart = cart;
			_reactions = reactions;
			_reviews = reviews;
			_current = current;
		}

		#region 找商品

		[HttpPost("search")]
		public async Task<ApiResponse<PagedResult<ProductCardDto>>> Search([FromBody] ProductSearchDto query, CancellationToken ct)
			=> ApiResponse<PagedResult<ProductCardDto>>.Ok(await _catalog.SearchAsync(query, new ProductScope(), ct));

		[HttpGet("{productId:int}")]
		public async Task<IActionResult> GetDetail(int productId, CancellationToken ct)
			=> await _products.GetDetailAsync(productId, ct) is { } product
				? Ok(ApiResponse<ProductDetailDto>.Ok(product))
				: NotFound(ApiResponse<ProductDetailDto>.Fail("這個商品不存在或已經下架"));

		/// <summary>選單用：分類與它的下一層</summary>
		[HttpGet("categories/{productTypeId:int}")]
		public async Task<IActionResult> GetCategory(int productTypeId, CancellationToken ct)
			=> await _products.GetCategoryAsync(productTypeId, ct) is { } category
				? Ok(ApiResponse<ProductCategoryDto>.Ok(category))
				: NotFound(ApiResponse<ProductCategoryDto>.Fail("找不到這個分類"));

		/// <summary>篩選欄的品牌</summary>
		[HttpGet("brands")]
		public async Task<ApiResponse<List<SupBrandsDto>>> GetBrands(CancellationToken ct)
			=> ApiResponse<List<SupBrandsDto>>.Ok(await _products.GetBrandsAsync(ct));

		/// <summary>篩選欄的屬性與選項</summary>
		[HttpGet("attributes")]
		public async Task<ApiResponse<List<AttributeWithOptionsDto>>> GetAttributes(CancellationToken ct)
			=> ApiResponse<List<AttributeWithOptionsDto>>.Ok(await _products.GetFilterAttributesAsync(ct));

		#endregion

		#region 購物車

		[HttpPost("add-to-cart")]
		public async Task<IActionResult> AddToCart([FromBody] AddToCartDto form, CancellationToken ct)
		{
			if (HasInvalidToken()) return Unauthorized(ApiResponse<object>.Fail("登入已過期，請重新登入"));
			await _cart.AddAsync(form, _current.TryGetUserNumberId(), ct);
			return Ok(ApiResponse<object>.Ok(null!, "已加入購物車"));
		}

		/// <summary>購物車裡一共幾件</summary>
		[HttpGet("cart-count")]
		public async Task<IActionResult> GetCartCount([FromQuery] string? sessionId, CancellationToken ct)
			=> HasInvalidToken()
				? Unauthorized(ApiResponse<int>.Fail("登入已過期，請重新登入"))
				: Ok(ApiResponse<int>.Ok(await _cart.CountAsync(_current.TryGetUserNumberId(), sessionId, ct)));

		/// <summary>帶了登入憑證但沒有通過（多半是過期）。這時要回 401 讓前台續期後重送，不能當成訪客處理</summary>
		private bool HasInvalidToken() => User.Identity?.IsAuthenticated != true && Request.Headers.Authorization.Count > 0;

		#endregion

		#region 收藏與按讚

		[HttpGet("{productId:int}/reactions")]
		public async Task<IActionResult> GetReactions(int productId, CancellationToken ct)
			=> await _reactions.GetAsync(productId, _current.TryGetUserNumberId(), ct) is { } reactions
				? Ok(ApiResponse<ProductReactionsDto>.Ok(reactions))
				: NotFound(ApiResponse<ProductReactionsDto>.Fail("找不到這個商品"));

		[HttpPut("{productId:int}/favorite")]
		[Authorize]
		public async Task<IActionResult> SetFavorite(int productId, [FromBody] SetReactionDto form, CancellationToken ct)
		{
			await _reactions.SetFavoriteAsync(productId, _current.GetRequiredUserNumberId(), form.On, ct);
			return await GetReactions(productId, ct);
		}

		[HttpPut("{productId:int}/like")]
		[Authorize]
		public async Task<IActionResult> SetLike(int productId, [FromBody] SetReactionDto form, CancellationToken ct)
		{
			await _reactions.SetLikeAsync(productId, _current.GetRequiredUserNumberId(), form.On, ct);
			return await GetReactions(productId, ct);
		}

		#endregion

		#region 評價

		/// <summary>可以寫評價時 data 是 null，不行時是原因</summary>
		[HttpGet("{productId:int}/review-check")]
		[Authorize]
		public async Task<ApiResponse<string?>> CheckReview(int productId, CancellationToken ct)
			=> ApiResponse<string?>.Ok(await _reviews.WhyNotAsync(productId, _current.GetRequiredUserNumberId(), ct));

		[HttpPost("{productId:int}/reviews")]
		[Authorize]
		[EnableRateLimiting(RateLimits.Submit)]
		public async Task<ApiResponse<object>> SubmitReview(int productId, [FromBody] SubmitReviewDto form, CancellationToken ct)
		{
			await _reviews.SubmitAsync(productId, _current.GetRequiredUserNumberId(), form, ct);
			return ApiResponse<object>.Ok(null!, "評價已送出，感謝您的分享");
		}

		#endregion
	}
}
