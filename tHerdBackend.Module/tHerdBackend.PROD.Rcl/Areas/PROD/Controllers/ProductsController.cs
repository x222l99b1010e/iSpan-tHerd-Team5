using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Core.Models;

namespace tHerdBackend.Products.Rcl.Areas.PROD.Controllers
{
	[Area("PROD")]
	public class ProductsController : Controller
    {
        private readonly IProductService _repo;
        private readonly IProductQueryService _qrepo;
        private readonly ILogger<ProductsController> _logger;

        // 列表每頁最多幾筆
        private const int MaxPageSize = 100;

        public ProductsController(IProductService repo, IProductQueryService qrepo, ILogger<ProductsController> logger)
        {
            _repo = repo;
            _qrepo = qrepo;
            _logger = logger;
        }

		// GET: Products/Index
		public async Task<IActionResult> Index()
        {
            await GetData();
            return View();
        }

        // 取得品牌選項
        private async Task LoadBrandOptionsAsync()
        {
            var brands = await _repo.LoadBrandOptionsAsync();
            ViewBag.BrandDtos = brands.Select(b => new LoadBrandOptionDto
            {
                BrandId = b.BrandId,
                BrandName = b.BrandName,
                BrandCode = b.BrandCode,
                SupplierName = b.SupplierName
            }).ToList();
        }

        // 取得產品分類
		private async Task GetAllProductTypesAsync()
		{
			var Types = await _repo.GetAllProductTypesAsync();
			ViewBag.TypeDtos = Types.Select(b => new ProdProductTypeConfigDto
			{
                ProductTypeId = b.ProductTypeId,
                ProductTypeCode = b.ProductTypeCode,
                ProductTypeName = b.ProductTypeName
			}).ToList();
		}

		// 取得系統代號
		private async Task GetSysCodes()
        {
            var syss = await _repo.GetSysCodes("PROD", new List<string> { "01" });
            ViewBag.Units = syss.Select(b => new SelectListItem
            {
                Value = b.CodeNo,
                Text = b.CodeDesc
            }).ToList();
        }

        private async Task GetData()
        {
            ViewData["Title"] = "商品管理";
            ViewData["Controller"] = "Products";
            ViewData["Area"] = "PROD";
            await GetSysCodes();
            await LoadBrandOptionsAsync();
            await GetAllProductTypesAsync();
        }

		public IActionResult AddSkuCard(int index)
		{
			// 新卡片預設啟用（存檔時採用表單的啟用勾選）
			var newSku = new ProdProductSkuDto
			{
				SkuCode = $"TEMP-{DateTime.UtcNow.Ticks}",
				IsActive = true
			};

			// 新卡片的規格值欄位由頁面上的 JS（refreshSpecOptions）依目前的規格群組產生
			ViewData["Index"] = index;

			return PartialView("_SkuCard", newSku);
		}


		[HttpGet]
        public async Task<IActionResult> Upsert(int? id)
        {
            var dto = id.HasValue ? await _repo.GetByIdAsync((int)id, null) : new ProdProductDetailDto();
            await GetData();
            return View("Upsert", dto);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Upsert(ProdProductDetailDto dto)
        {
            foreach (var k in new[]
            {
                     nameof(dto.CreatorNm),
                     nameof(dto.ReviserNm),
                     nameof(dto.SupplierName),
                     nameof(dto.ProductTypeDesc),
                     nameof(dto.BrandName),
					 nameof(dto.Seo)
			})
            ModelState.Remove(k);

			if (string.IsNullOrWhiteSpace(dto.ProductCode))
			{
				dto.ProductCode = $"P-{DateTime.UtcNow:yyyyMMddHHmmss}";
				ModelState.Remove(nameof(dto.ProductCode)); // 關鍵！
			}

            var (isValid, errorMsg) = await _repo.ValidateProductAsync(dto);
			if (!isValid)
			{
				ViewBag.ErrorMessage = errorMsg;
				await GetData();
				return View("Upsert", dto);
			}

            // 圖片欄位只用 ImgId 與順序存檔，網址、替代文字、說明是畫面顯示用的，不驗證
            foreach (var key in ModelState.Keys.Where(k => k.StartsWith("Images")).ToList())
                ModelState.Remove(key);

            if (!ModelState.IsValid)
            {
                var firstError = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m));

                ViewBag.ErrorMessage = firstError ?? "資料有誤，請檢查後再存檔";
                await GetData();
                return View("Upsert", dto);
            }
            try
            {
                if (dto.ProductId > 0) { await _repo.UpdateAsync(dto); } else { await _repo.CreateAsync(dto); }
            }
            catch (UserFacingException ex)
            {
                ViewBag.ErrorMessage = ex.Message;
                await GetData();
                return View("Upsert", dto);
            }

            TempData["SuccessMessage"] = "資料已成功儲存！";

            return RedirectToAction("Index");
        }

		[HttpGet]
		public async Task<IActionResult> GetProducts(
	        int? brandId,
	        int? productTypeId,
	        bool? isPublished,
	        string? keyword = null,
			int? productId = null,
			int pageIndex = 1,
	        int pageSize = 20,
	        string? sortBy = null,
	        bool sortDesc = false)
		{
			try
			{
				var query = new ProductFilterQueryDto
				{
					PageIndex = Math.Max(1, pageIndex),
					PageSize = Math.Clamp(pageSize, 1, MaxPageSize),
					Keyword = keyword?.Trim(),
					BrandId = brandId,
					ProductTypeId = productTypeId,
					SortBy = sortBy,
					SortDesc = sortDesc,
					ProductId = productId,
                    IsPublished = isPublished
                };

				var (list, totalCount) = await _repo.GetAllAsync(query);

                // === 回傳 DataTables 標準格式 ===
                return Json(new
                {
                    draw = Request.Query["draw"].FirstOrDefault(), // DataTables 自動帶
                    recordsTotal = totalCount,                     // 總筆數（未篩選）
                    recordsFiltered = totalCount,                  // 篩選後筆數
                    data = list                                    // 當頁資料
                });
            }
			catch (Exception ex)
			{
                _logger.LogError(ex, "查詢商品列表失敗");
                return StatusCode(500, new
                {
                    error = "伺服器錯誤",
                    message = "查詢商品時發生錯誤，請稍後再試"
                });
            }
		}
	}
}
