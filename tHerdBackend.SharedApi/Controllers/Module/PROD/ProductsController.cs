using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.DTOs.PROD.ord;
using tHerdBackend.Core.DTOs.PROD.sup;
using tHerdBackend.Core.DTOs.PROD.user;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Infra.Models;
using tHerdBackend.Infra.Repository.PROD;

namespace tHerdBackend.SharedApi.Controllers.Module.PROD
{
	[ApiController]
	[Area("prod")]
	[Route("api/[area]/[controller]")]
	public class ProductsController : ControllerBase
	{
		private readonly IProductsForApiService _service;  // 服務注入
		private readonly UserManager<ApplicationUser> _userMgr;
		private readonly ApplicationDbContext _appDb;  // Identity 專用
		private readonly ILogger<ProductsController> _logger;

		// 建構子注入 Service
		public ProductsController(IProductsForApiService service,
			UserManager<ApplicationUser> userMgr,
			ApplicationDbContext appDb,
			ILogger<ProductsController> logger)
		{
			_userMgr = userMgr;
			_appDb = appDb;
			_service = service;
			_logger = logger;
		}

        /// <summary>
        /// 前台：查詢產品清單 (支援關鍵字、分類、價格區間、分頁)
        /// </summary>
        /// <param name="query">查詢條件</param>
        /// <param name="ct">連線</param>
        /// <returns></returns>
        [AllowAnonymous]  // 不用 JWT，前台也能看
        [HttpPost("search")]
		public async Task<IActionResult> SearchProducts(
			[FromBody] ProductFrontFilterQueryDto query,
			CancellationToken ct = default)
		{
            try
            {
                var result = await _service.GetFrontProductListAsync(query, ct);

                return Ok(ApiResponse<PagedResult<ProdProductSearchDto>>.Ok(result));
            }
            catch (UserFacingException ex)
            {
                return BadRequest(ApiResponse<string>.Fail(ex.Message));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "查詢商品清單失敗");
                return StatusCode(500, ApiResponse<string>.Fail("查詢商品時發生錯誤，請稍後再試"));
            }
        }

        /// <summary>
        /// 前台：查詢產品詳細
        /// </summary>
        /// <param name="id">商品編號</param>
        /// <param name="ct">連線</param>
        /// <returns></returns>
        [AllowAnonymous]  // 不用 JWT，前台也能看
        [HttpGet("{productId:int}")]
        public async Task<IActionResult> GetProductDetail(
            int productId, int? skuId, CancellationToken ct = default)
        {
            try
            {
                var result = await _service.GetFrontProductListAsync(productId, skuId, ct);

                if (result == null)
                    return NotFound(ApiResponse<string>.Fail("找不到商品"));

                return Ok(ApiResponse<ProdProductDetailDto>.Ok(result));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "查詢商品明細失敗 ProductId={ProductId}", productId);
                return StatusCode(500, ApiResponse<string>.Fail("查詢商品時發生錯誤，請稍後再試"));
            }
        }

        /// <summary>
        /// 前台：查詢產品分類
        /// </summary>
        /// <returns></returns>
        [HttpGet("ProductTypetree/{id:int}")]
        [AllowAnonymous]
        public async Task<IActionResult> GetProductTypeTree(int? id,
            CancellationToken ct = default)
        {
            try
            {
                var data = await _service.GetProductTypeTreeAsync(id, ct);
                return Ok(ApiResponse<IEnumerable<ProductTypeTreeDto>>.Ok(data));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "查詢商品分類失敗 Id={Id}", id);
                return StatusCode(500, ApiResponse<string>.Fail("查詢商品分類時發生錯誤，請稍後再試"));
            }
        }

        /// <summary>
        /// 加入購物車（以 Sku 為主）
        /// </summary>
        [AllowAnonymous]
        [HttpPost("add-to-cart")]
        public async Task<IActionResult> AddShoppingCartAsync([FromBody] AddToCartDto dto, CancellationToken ct = default)
        {
            try
            {
                if (dto == null)
                    return BadRequest(ApiResponse<string>.Fail("參數錯誤：Body 為空"));

                if (HasInvalidToken())
                    return Unauthorized(ApiResponse<string>.Fail("登入已過期，請重新登入"));

                // 會員編號只取登入資訊；單價由後端從 SKU 取（Repository 不採用 dto.UnitPrice）
                dto.UserNumberId = await TryGetCurrentUserNumberIdAsync();

                var cartId = await _service.AddShoppingCartAsync(dto, ct);

                if (cartId <= 0)
                    return NotFound(ApiResponse<string>.Fail("找不到商品或加入失敗"));

                return Ok(ApiResponse<int>.Ok(cartId, "商品已成功加入購物車"));
            }
            catch (UserFacingException ex)
            {
                return BadRequest(ApiResponse<string>.Fail(ex.Message));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "加入購物車失敗 SkuId={SkuId}", dto?.SkuId);
                return StatusCode(500, ApiResponse<string>.Fail("加入購物車時發生錯誤，請稍後再試"));
            }
        }

        /// <summary>
        /// 取得購物車即時數量
        /// </summary>
        [AllowAnonymous]
        [HttpGet("get-summary-cart")]
        public async Task<IActionResult> GetCartSummaryAsync([FromQuery] string? sessionId, CancellationToken ct = default)
        {
            try
            {
                if (HasInvalidToken())
                    return Unauthorized(ApiResponse<string>.Fail("登入已過期，請重新登入"));

                // 會員看自己的購物車（取自登入資訊）；訪客只能用自己的訪客編號
                // 前端仍會帶 userNumberId 參數，這裡不採用
                var userNumberId = await TryGetCurrentUserNumberIdAsync();
                var result = await _service.GetCartSummaryAsync(userNumberId, sessionId, ct);

                return Ok(ApiResponse<dynamic>.Ok(result));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "查詢購物車摘要失敗");
                return StatusCode(500, ApiResponse<string>.Fail("查詢購物車時發生錯誤，請稍後再試"));
            }
        }

        /// <summary>
        /// 取得所有啟用品牌（前台用）
        /// </summary>
        [AllowAnonymous]
        [HttpGet("get-brands-all")]
        public async Task<IActionResult> GetBrandsAll()
        {
            try
            {
                var result = await _service.GetBrandsAll();
                return Ok(ApiResponse<List<SupBrandsDto>>.Ok(result));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "查詢品牌清單失敗");
                return StatusCode(500, ApiResponse<string>.Fail("查詢品牌時發生錯誤，請稍後再試"));
            }
        }

        /// <summary>
        /// 搜尋品牌名稱（關鍵字）
        /// </summary>
        [AllowAnonymous]
        [HttpGet("search-brands")]
        public async Task<IActionResult> SearchBrands([FromQuery] string keyword)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(keyword))
                    return BadRequest(ApiResponse<string>.Fail("搜尋關鍵字不可為空"));
                if (keyword.Trim().Length > 100)
                    return BadRequest(ApiResponse<string>.Fail("搜尋關鍵字最多 100 字"));

                var result = await _service.SearchBrands(keyword.Trim());
                return Ok(ApiResponse<List<SupBrandsDto>>.Ok(result));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "搜尋品牌失敗");
                return StatusCode(500, ApiResponse<string>.Fail("搜尋品牌時發生錯誤，請稍後再試"));
            }
        }

        /// <summary>
        /// 取得屬性
        /// </summary>
        [AllowAnonymous]
        [HttpGet("get-att")]
        public async Task<IActionResult> GetFilterAttributes(CancellationToken ct = default)
        {
            try
            {
                var result = await _service.GetFilterAttributesAsync(ct);
                return Ok(ApiResponse<List<AttributeWithOptionsDto>>.Ok(result));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "查詢篩選屬性失敗");
                return StatusCode(500, ApiResponse<string>.Fail("查詢篩選條件時發生錯誤，請稍後再試"));
            }
        }

		/// <summary>
		/// 檢查目前使用者是否對指定商品按讚過（未登入者回傳 false）
		/// </summary>
		[HttpGet("check/{productId:int}")]
		[AllowAnonymous] // 前台可匿名呼叫
		public async Task<IActionResult> CheckLikeStatus(int productId, CancellationToken ct)
		{
			if (productId <= 0)
				return BadRequest(ApiResponse<string>.Fail("商品 ID 錯誤"));

			try
			{
				var numberId = await GetCurrentUserNumberIdAsync();
				var isLiked = await _service.HasUserLikedProductAsync(numberId, productId, ct);
				return Ok(new { isLiked });
			}
			catch (UnauthorizedAccessException)
			{
				// 未登入的使用者不報錯，直接回傳 false
				return Ok(new { isLiked = false });
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "檢查按讚狀態失敗 ProductId={ProductId}", productId);
				return StatusCode(500, ApiResponse<string>.Fail("檢查按讚狀態時發生錯誤，請稍後再試"));
			}
		}

		/// <summary>
		/// 按讚 / 取消讚（僅登入者可操作）
		/// </summary>
		[HttpPost("toggle")]
		[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)] 
		public async Task<IActionResult> ToggleLike([FromBody] ToggleLikeDto dto, CancellationToken ct)
		{
			if (dto == null || dto.ProductId <= 0)
				return BadRequest(ApiResponse<string>.Fail("商品 ID 錯誤"));

			try
			{
				var numberId = await GetCurrentUserNumberIdAsync();
				var result = await _service.ToggleLikeAsync(numberId, dto.ProductId, ct);

				return Ok(ApiResponse<object>.Ok(new
				{
					isLiked = result.IsLiked,
					message = result.Message
				}));
			}
			catch (UnauthorizedAccessException)
			{
				return Unauthorized(ApiResponse<string>.Fail("請先登入再進行按讚操作"));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "按讚失敗 ProductId={ProductId}", dto.ProductId);
				return StatusCode(500, ApiResponse<string>.Fail("按讚時發生錯誤，請稍後再試"));
			}
		}

		/// <summary>
		/// 請求帶了登入憑證但驗證沒過（多半是過期）。這時要回 401 讓前台續期後重送，不能當成訪客處理
		/// </summary>
		private bool HasInvalidToken()
			=> User.Identity?.IsAuthenticated != true && Request.Headers.Authorization.Count > 0;

		/// <summary>
		/// 取得登入會員的編號；沒有登入（或 token 無效）時回 null
		/// </summary>
		private async Task<int?> TryGetCurrentUserNumberIdAsync()
		{
			var userId = _userMgr.GetUserId(User);
			if (string.IsNullOrEmpty(userId))
				return null;

			var numberId = await _appDb.Users.AsNoTracking()
				.Where(u => u.Id == userId)
				.Select(u => u.UserNumberId)
				.FirstOrDefaultAsync();

			return numberId > 0 ? numberId : null;
		}

		/// <summary>
		/// 取得現有使用者
		/// </summary>
		/// <returns></returns>
		/// <exception cref="UnauthorizedAccessException"></exception>
		/// <exception cref="KeyNotFoundException"></exception>
		private async Task<int> GetCurrentUserNumberIdAsync()
		{
			var userId = _userMgr.GetUserId(User);
			if (string.IsNullOrEmpty(userId))
				throw new UnauthorizedAccessException("未登入");

			var numberId = await _appDb.Users.AsNoTracking()
				.Where(u => u.Id == userId)
				.Select(u => u.UserNumberId)
				.FirstOrDefaultAsync();

			if (numberId == 0)
				throw new KeyNotFoundException("找不到使用者或 UserNumberId 無效");

			return numberId;
		}

        /// <summary>
        /// 取得目前最新產品收藏及按讚數
        /// </summary>
        /// <param name="productId"></param>
        /// <returns></returns>
		// 查詢用 GET；前台目前送 POST，保留相容
		[HttpGet("stats/{productId:int}")]
		[HttpPost("stats/{productId:int}")]
        public async Task<IActionResult> GetProductStats(int productId)
        {
            if (productId <= 0)
                return BadRequest(ApiResponse<string>.Fail("商品 ID 錯誤"));

            try
            {
                var stats = await _service.GetProductStats(productId);

                return Ok(ApiResponse<ProductStatsDto>.Ok(stats));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "查詢商品統計失敗 ProductId={ProductId}", productId);
                return StatusCode(500, ApiResponse<string>.Fail("查詢商品統計時發生錯誤，請稍後再試"));
            }
        }

        /// <summary>
        /// 檢查目前登入的使用者是否有資格撰寫商品評價
        /// 條件：已登入 + 曾購買過該商品
        /// </summary>
        [HttpGet("check-can-review/{productId:int}")]
        [AllowAnonymous]
        public async Task<IActionResult> CheckCanReview(int productId, CancellationToken ct)
        {
            if (productId <= 0)
                return BadRequest(ApiResponse<string>.Fail("商品 ID 錯誤"));

            try
            {
                var numberId = await GetCurrentUserNumberIdAsync();
                bool hasPurchased = await _service.HasUserPurchasedProductAsync(numberId, productId, ct);

                return Ok(ApiResponse<object>.Ok(new
                {
                    hasPurchased,
                    message = hasPurchased
                        ? "您可撰寫此商品評價"
                        : "請先購買後才能撰寫評價"
                }));
            }
            catch (UnauthorizedAccessException)
            {
                return Ok(ApiResponse<object>.Ok(new
                {
                    hasPurchased = false,
                    message = "請先登入再撰寫評價"
                }));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "檢查評價資格失敗 ProductId={ProductId}", productId);
                return StatusCode(500, ApiResponse<string>.Fail("檢查評價資格時發生錯誤，請稍後再試"));
            }
        }

        /// <summary>
        /// 前台：提交商品評價
        /// </summary>
        [HttpPost("submit-review")]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        public async Task<IActionResult> SubmitReview([FromBody] SubmitReviewDto dto, CancellationToken ct)
        {
            if (dto == null || dto.ProductId <= 0)
                return BadRequest(ApiResponse<string>.Fail("商品資訊錯誤"));

            try
            {
                var numberId = await GetCurrentUserNumberIdAsync();

                // 呼叫 service 寫入資料庫
                var result = await _service.SubmitReviewAsync(numberId, dto, ct);

                if (!result.Success)
                    return BadRequest(ApiResponse<string>.Fail(result.Message));

                return Ok(ApiResponse<string>.Ok("評價提交成功"));
            }
            catch (UnauthorizedAccessException)
            {
                return Unauthorized(ApiResponse<string>.Fail("請先登入再撰寫評價"));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "提交評價失敗 ProductId={ProductId}", dto.ProductId);
                return StatusCode(500, ApiResponse<string>.Fail("提交評價時發生錯誤，請稍後再試"));
            }
        }
    }
}
