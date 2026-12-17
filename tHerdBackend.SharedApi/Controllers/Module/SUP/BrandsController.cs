using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.SUP.Brand;
using tHerdBackend.Core.DTOs.SUP.BrandLayout;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Services.SUP;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Infra.Models.Sup;

namespace tHerdBackend.SharedApi.Controllers.Module.SUP
{
	[ApiController]
	[Route("api/[folder]/[controller]")]
	[Authorize]
	public class BrandsController : ControllerBase
	{
		private readonly IBrandService _service;// 處理品牌基本資料
		private readonly IBrandLayoutService _layoutService; // 處理品牌版面配置
		private readonly IBrandLogoService _brandLogoService;
		private readonly ILogger<BrandsController> _logger;
		private readonly IBrandAssetsService _assetsService;

		public BrandsController(
			IBrandService service,
			IBrandLayoutService layoutService,
			IBrandLogoService brandLogoService,
			ILogger<BrandsController> logger,
			IBrandAssetsService assetsService)
		{
			_service = service;
			_layoutService = layoutService;
			_brandLogoService = brandLogoService;
			_logger = logger;
			_assetsService = assetsService;
		}

		#region 查品牌

		/// <summary>
		/// 取得品牌清單，可依條件篩選：
		/// - isActive=true/false → 篩選啟用或未啟用品牌
		/// - isDiscountActive=true/false → 篩選有折扣或無折扣品牌
		/// - isFeatured=true/false → 篩選精選或非精選品牌
		/// 未傳入 (null) 則不篩選該條件
		/// </summary>
		// GET /api/sup/Brands
		[HttpGet]
		[AllowAnonymous] // 此查詢功能通常前後台都會用到，可允許匿名存取
		public async Task<IActionResult> GetBrands(
			bool? isActive = null,
			bool? isDiscountActive = null,
			bool? isFeatured = null)
		{
			try
			{
				var brands = await _service.GetFilteredAsync(isActive, isDiscountActive, isFeatured);

				if (brands == null || !brands.Any())
				{
					// 為了前端處理方便，即使找不到資料也回傳 HTTP 200 與空陣列
					return Ok(new List<BrandDto>());
				}

				return Ok(brands);
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "品牌 API 發生錯誤");
				// 記錄日誌 (Log) 的好地方
				return StatusCode(500, new { success = false, message = "系統錯誤，請稍後再試" });
			}
		}

		/// <summary>
		/// 查單一品牌
		/// </summary>
		/// <param name="id">品牌編號</param>
		// GET /api/sup/Brands/{id}
		[HttpGet("{id}")]
		[AllowAnonymous] // 同樣，查詢單一品牌也可能用於前台
		public async Task<IActionResult> GetByBrandId(int id)
		{
			try
			{
				var brand = await _service.GetByIdAsync(id);
				if (brand == null)
					return NotFound(new { success = false, message = "找不到該品牌" });
				return Ok(brand);
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "品牌 API 發生錯誤");
				return StatusCode(500, new { success = false, message = "系統錯誤，請稍後再試" });
			}
		}

		#endregion

		#region 查品牌折扣

		/// <summary>
		/// 查詢所有品牌的折扣資料
		/// </summary>
		// GET /api/sup/Brands/discounts
		[HttpGet("discounts")]
		[AllowAnonymous]
		public async Task<ActionResult<ApiResponse<List<BrandDiscountDto>>>> GetAllBrandDiscounts()
		{
			try
			{
				var list = await _service.GetAllDiscountsAsync();
				return Ok(ApiResponse<List<BrandDiscountDto>>.Ok(list));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "品牌 API 發生錯誤");
				return StatusCode(500, ApiResponse<List<BrandDiscountDto>>.Fail("查詢品牌折扣失敗，請稍後再試"));
			}
		}

		/// <summary>
		/// 依品牌ID查詢該品牌的折扣資料
		/// </summary>
		// GET /api/sup/Brands/discount/bybrand/{brandId}
		[HttpGet("discount/bybrand/{brandId}")]
		[AllowAnonymous]
		public async Task<IActionResult> GetDiscountByBrandId(int brandId)
		{
			try
			{
				var brandExists = await _service.CheckBrandExistsAsync(brandId);
				if (!brandExists)
				{
					return Ok(ApiResponse<BrandDiscountDto>.Fail("找不到該品牌ID"));
				}

				var discount = await _service.GetDiscountByBrandIdAsync(brandId);
				if (discount == null || discount.DiscountRate is null)
				{
					return Ok(ApiResponse<BrandDiscountDto>.Fail("沒有找到該品牌的折扣資料"));
				}

				return Ok(ApiResponse<BrandDiscountDto>.Ok(discount, "查詢成功"));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "品牌 API 發生錯誤");
				return Ok(ApiResponse<BrandDiscountDto>.Fail("系統錯誤，請稍後再試"));
			}
		}

		#endregion

		#region 查品牌按讚數

		/// <summary>
		/// 取得指定品牌的按讚數。
		/// </summary>
		// GET /api/sup/Brands/LikeCount/{id}
		[HttpGet("LikeCount/{id}")]
		[AllowAnonymous]
		public async Task<IActionResult> GetBrandLikeCount(int id)
		{
			try
			{
				var likeCount = await _service.GetLikeCountAsync(id);
				if (likeCount == null)
					return NotFound(new { success = false, message = "找不到該品牌" });
				return Ok(new { BrandId = id, LikeCount = likeCount });
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "品牌 API 發生錯誤");
				return StatusCode(500, new { success = false, message = "系統錯誤，請稍後再試" });
			}
		}

		#endregion

		#region 品牌版面 layouts API

		// 前台只提供「取得啟用中版面」；版面的新增、修改、啟用、刪除與歷史列表只在後台（SUP/Brands）。

		/// <summary>
		/// 取得目前啟用中的品牌 Layout（IsActive = 1）
		/// </summary>
		// GET /api/sup/Brands/{brandId}/layout/active
		[HttpGet("{brandId}/layout/active")]
		[AllowAnonymous] // 前台顯示頁面需要，允許匿名
		public async Task<IActionResult> GetActiveLayout(int brandId)
		{
			try
			{
				var layout = await _layoutService.GetActiveLayoutAsync(brandId);
				if (layout == null)
				{
					return Ok(new
					{
						success = true,
						message = "目前沒有啟用中的版面設定。",
						orderedBlocks = new string[0]
					});
				}

				return Ok(layout);
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "品牌 API 發生錯誤");
				return StatusCode(500, new { success = false, message = "伺服器錯誤，請稍後再試" });
			}
		}


		#endregion

		#region 前台查

		/// <summary>
		/// 依品牌名稱首字母分組的品牌清單 (可依條件篩選)，回傳分組列表
		/// 給 Brands A–Z 頁使用
		/// </summary>
		[HttpGet("grouped")]
		[AllowAnonymous]
		// GET /api/sup/Brands/grouped
		public async Task<IActionResult> GetBrandsGroupedByFirstLetter(
			bool? isActive = null,
			bool? isDiscountActive = null,
			bool? isFeatured = null,
			CancellationToken ct = default)
		{
			try
			{
				var brands = await _service.GetFilteredAsync(isActive, isDiscountActive, isFeatured);
				if (brands == null || !brands.Any())
					return Ok(ApiResponse<List<BrandGroupDto>>.Ok(new List<BrandGroupDto>(), "無符合條件的品牌"));

				// 建立 Logo 快取
				await _brandLogoService.BuildLogoMapAsync(ct);

				string GetGroupKey(string name)
				{
					if (string.IsNullOrWhiteSpace(name)) return "0-9";
					var ch = name.Trim()[0];
					if (char.IsDigit(ch)) return "0-9";
					var upper = char.ToUpper(ch);
					return upper >= 'A' && upper <= 'Z' ? upper.ToString() : "0-9";
				}

				var dict = brands
					.GroupBy(b => GetGroupKey(b.BrandName))
					.ToDictionary(
						g => g.Key,
						g => g.OrderBy(b => b.BrandName)
							.Select(b => new BrandGroupItemDto
							{
								BrandId = b.BrandId,
								BrandName = b.BrandName,
								BrandCode = b.BrandCode,
								IsActive = b.IsActive,
								IsFeatured = b.IsFeatured,
								DiscountRate = b.DiscountRate,
								IsDiscountActive = b.IsDiscountActive,
								LogoUrl = _brandLogoService.TryResolve(b.BrandName, b.BrandCode)
							}).ToList()
					);

				var result = new List<BrandGroupDto>
		{
			new() { Letter = "0-9", Brands = dict.ContainsKey("0-9") ? dict["0-9"] : new() }
		};

				for (char c = 'A'; c <= 'Z'; c++)
				{
					var key = c.ToString();
					result.Add(new BrandGroupDto
					{
						Letter = key,
						Brands = dict.ContainsKey(key) ? dict[key] : new()
					});
				}

				return Ok(ApiResponse<List<BrandGroupDto>>.Ok(result, "品牌分組載入成功"));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "品牌 API 發生錯誤");
				return StatusCode(500, ApiResponse<List<BrandGroupDto>>.Fail("品牌分組載入失敗，請稍後再試"));
			}
		}

		/// <summary>
		/// 取得啟用中品牌 Logo URL
		/// 從 SYS_AssetFile 表中找出 FolderId = 56 且 IsActive = 1 的圖片，回傳 { brandName, logoUrl } 清單。
		/// </summary>
		[HttpGet("logos")]
		[AllowAnonymous]
		// GET /api/sup/Brands/logos		
		public async Task<IActionResult> GetActiveBrandLogos(CancellationToken ct)
		{
			try
			{
				var logos = await _brandLogoService.BuildLogoMapAsync(ct);
				if (logos == null || logos.Count == 0)
					return Ok(ApiResponse<object>.Ok(new List<object>(), "目前沒有啟用中的品牌 Logo"));

				var result = logos.Select(kv => new
				{
					BrandName = kv.Key,
					LogoUrl = kv.Value
				}).ToList();

				return Ok(ApiResponse<object>.Ok(result, "成功取得啟用中品牌 Logo"));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "品牌 API 發生錯誤");
				return StatusCode(500, ApiResponse<object>.Fail("取得品牌 Logo 發生錯誤，請稍後再試"));
			}
		}


		/// <summary>
		/// 取得精選品牌清單 (平面列表)，給 Brands A–Z 或首頁 Carousel 使用
		/// IsActive = true 且 IsFeatured = true 的品牌並透過 _brandLogoService 補上 logoUrl
		/// </summary>
		[HttpGet("featured")]
		[AllowAnonymous]
		// GET /api/sup/Brands/featured
		public async Task<IActionResult> GetFeaturedBrands(CancellationToken ct = default)
		{
			try
			{
				var brands = await _service.GetFilteredAsync(isActive: true, isDiscountActive: null, isFeatured: true);
				if (brands == null || !brands.Any())
					return Ok(ApiResponse<List<object>>.Ok(new List<object>(), "目前沒有精選品牌"));

				// 先建立 Logo 快取
				await _brandLogoService.BuildLogoMapAsync(ct);

				// 將品牌轉為前端使用格式
				var result = brands
					.OrderBy(b => b.BrandName)
					.Select(b => new
					{
						brandId = b.BrandId,
						brandName = b.BrandName,
						brandCode = b.BrandCode,
						isActive = b.IsActive,
						isFeatured = b.IsFeatured,
						discountRate = b.DiscountRate,
						isDiscountActive = b.IsDiscountActive,
						logoUrl = _brandLogoService.TryResolve(b.BrandName, b.BrandCode)
					})
					.ToList();

				return Ok(ApiResponse<object>.Ok(result, "成功取得精選品牌"));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "品牌 API 發生錯誤");
				return StatusCode(500, ApiResponse<object>.Fail("取得精選品牌時發生錯誤，請稍後再試"));
			}
		}


		/// <summary>
		/// 取得品牌詳頁（Banner、分類按鈕、Accordion）
		/// </summary>
		/// <param name="brandId">品牌 Id</param>
		/// <param name="ct">取消權杖</param>
		/// <returns>BrandDetailDto</returns>
		/// <remarks>
		/// 資料來源：
		/// - Banner：SUP_Brand.ImgId → SYS_AssetFile.FileUrl
		/// - Buttons：SUP_BrandProductTypeFilter（依 ButtonOrder 排序，回傳 Text/Order/Id）
		/// - Accordions：SUP_BrandAccordionContent（以 Content 分組，組內依 OrderSeq 排序）
		/// </remarks>
		[HttpGet("{brandId:int}/detail")]
		[AllowAnonymous]
		[ProducesResponseType(typeof(ApiResponse<BrandDetailDto>), StatusCodes.Status200OK)]
		[ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
		[ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status500InternalServerError)]
		// GET /api/sup/Brands/{brandId}/detail
		public async Task<IActionResult> GetDetail([FromRoute] int brandId, CancellationToken ct)
		{
			try
			{
				var dto = await _service.GetBrandDetailAsync(brandId, ct);
				if (dto == null)
					return Ok(ApiResponse<BrandDetailDto>.Fail("品牌不存在或已停用"));

				return Ok(ApiResponse<BrandDetailDto>.Ok(dto));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "GetDetail failed. brandId={BrandId}", brandId);
				return StatusCode(StatusCodes.Status500InternalServerError,
					ApiResponse<BrandDetailDto>.Fail("發生錯誤，請稍後再試"));
			}
		}


		/// <summary>
		/// 取得品牌內容圖片（右側用，不分組）
		/// 僅取 SYS_AssetFile.IsActive = 1，依 CreatedDate 遞增排序。
		/// 若 altText 未提供，預設使用品牌名稱。
		/// </summary>
		/// <param name="brandId">品牌 Id</param>
		/// <param name="folderId">檔案資料夾 Id，預設 8</param>
		/// <param name="altText">圖片替代文字過濾（預設為品牌名稱）</param>
		[HttpGet("{brandId:int}/content-images")]
		[AllowAnonymous] // 視需求開放或拿掉
		[ProducesResponseType(typeof(ApiResponse<BrandContentImagesDto>), StatusCodes.Status200OK)]
		[ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
		[ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status500InternalServerError)]
		// GET /api/sup/Brands/{brandId}/content-images
		public async Task<IActionResult> GetBrandContentImages(
			[FromRoute] int brandId,
			[FromQuery] int folderId = 8,
			[FromQuery] string? altText = null,
			CancellationToken ct = default)
		{
			try
			{
				// 1) 驗證品牌是否存在且啟用
				if (!await _service.CheckBrandExistsAsync(brandId))
					return NotFound(ApiResponse<object>.Fail("品牌不存在或已停用"));

				// 2) 取圖片（Service 內會預設 altText=name）
				var dto = await _assetsService.GetRightImagesAsync(brandId, folderId, altText, ct);
				return Ok(ApiResponse<BrandContentImagesDto>.Ok(dto, "成功取得內容圖片"));

			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "GetBrandContentImages failed. brandId={BrandId}, folderId={FolderId}, altText={AltText}", brandId, folderId, altText);
				return StatusCode(StatusCodes.Status500InternalServerError,
					ApiResponse<object>.Fail("取得內容圖片發生錯誤，請稍後再試"));
			}
		}


		/// <summary>
		/// 取得品牌綜合資訊（商品數、被收藏數、建立時間->距今天數、供應商名稱、產品總銷量）
		/// </summary>
		/// <param name="brandId">品牌 Id</param>
		/// <returns>品牌資訊</returns>
		[AllowAnonymous]
		[HttpGet("{brandId}/overview")]
		public async Task<IActionResult> GetBrandOverviewAsync(int brandId)
		{
			try
			{
				var dto = await _service.GetBrandOverviewAsync(brandId);
				if (dto == null)
				{
					return NotFound(new { success = false, message = "找不到該品牌" });
				}
				return Ok(ApiResponse<object>.Ok(dto, ""));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "GetBrandOverview failed. brandId={BrandId}", brandId);
				return BadRequest(ApiResponse<string>.Fail("系統錯誤，請稍後再試"));
			}

		}

		/// <summary>
		/// 取得品牌銷售Top10排行榜
		/// </summary>
		[AllowAnonymous]
		[HttpGet("top-sales")]
		public async Task<IActionResult> GetTopBrandsBySales()
		{
			try
			{
				var data = await _service.GetTopBrandsBySalesAsync(10);
				return Ok(ApiResponse<List<BrandSalesRankingDto>>.Ok(data, ""));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "GetTopBrandsBySales error");
				return BadRequest(ApiResponse<string>.Fail("系統錯誤，請稍後再試"));
			}
		}


		#region 取單一區塊內容
		/// <summary>取得單一 Accordion 內容（依 contentId）</summary>
		[HttpGet("{brandId:int}/accordion/{contentId:int}")]
		[AllowAnonymous]
		[ProducesResponseType(typeof(ApiResponse<BrandAccordionContentDto>), StatusCodes.Status200OK)]
		[ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
		[ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status500InternalServerError)]
		public async Task<IActionResult> GetAccordion(int brandId, int contentId, CancellationToken ct)
		{
			try
			{
				if (!await _service.CheckBrandExistsAsync(brandId))
					return NotFound(ApiResponse<object>.Fail("品牌不存在或已停用"));

				var dto = await _service.GetAccordionAsync(brandId, contentId, ct);
				if (dto == null)
					return NotFound(ApiResponse<object>.Fail("找不到該 Accordion 內容"));

				return Ok(ApiResponse<BrandAccordionContentDto>.Ok(dto, ""));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "GetAccordion failed. brandId={BrandId}, contentId={ContentId}", brandId, contentId);
				return StatusCode(StatusCodes.Status500InternalServerError, ApiResponse<object>.Fail("系統錯誤，請稍後再試"));
			}
		}

		/// <summary>取得單一 Article 內容（依 contentId）</summary>
		[HttpGet("{brandId:int}/article/{contentId:int}")]
		[AllowAnonymous]
		[ProducesResponseType(typeof(ApiResponse<BrandArticleDto>), StatusCodes.Status200OK)]
		[ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
		[ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status500InternalServerError)]
		public async Task<IActionResult> GetArticle(int brandId, int contentId, CancellationToken ct)
		{
			try
			{
				if (!await _service.CheckBrandExistsAsync(brandId))
					return NotFound(ApiResponse<object>.Fail("品牌不存在或已停用"));

				var dto = await _service.GetArticleAsync(brandId, contentId, ct);
				if (dto == null)
					return NotFound(ApiResponse<object>.Fail("找不到該文章內容"));

				return Ok(ApiResponse<BrandArticleDto>.Ok(dto, ""));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "GetArticle failed. brandId={BrandId}, contentId={ContentId}", brandId, contentId);
				return StatusCode(StatusCodes.Status500InternalServerError, ApiResponse<object>.Fail("系統錯誤，請稍後再試"));
			}
		}

		/// <summary>取得品牌 Banner（SUP_Brand.ImgId → SYS_AssetFile.FileUrl），可附 linkUrl</summary>
		[HttpGet("{brandId:int}/banner")]
		[AllowAnonymous]
		[ProducesResponseType(typeof(ApiResponse<BannerDto>), StatusCodes.Status200OK)]
		[ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
		[ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status500InternalServerError)]
		public async Task<IActionResult> GetBrandBanner(int brandId, [FromQuery] string? linkUrl, CancellationToken ct)
		{
			try
			{
				// 先檢查品牌是否存在
				var brandExists = await _service.CheckBrandExistsAsync(brandId);
				if (!brandExists)
					return NotFound(ApiResponse<object>.Fail("找不到該品牌"));

				// 再查 Banner
				var dto = await _service.GetBannerAsync(brandId, linkUrl, ct);
				if (dto == null)
					return NotFound(ApiResponse<object>.Fail("該品牌目前沒有 Banner"));

				return Ok(ApiResponse<BannerDto>.Ok(dto, ""));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "GetBrandBanner failed. brandId={BrandId}", brandId);
				return StatusCode(StatusCodes.Status500InternalServerError, ApiResponse<object>.Fail("系統錯誤，請稍後再試"));
			}
		}


		#endregion

		#endregion

	}
}