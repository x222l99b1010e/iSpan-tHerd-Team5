using iText.IO.Font;
using iText.IO.Font.Constants;
using iText.Kernel.Font;
using iText.Kernel.Pdf;
using iText.Layout;
using iText.Layout.Element;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OfficeOpenXml;
using System.Globalization;
using System.Text;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.SUP.Stock;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Infra.Models;
using tHerdBackend.SUP.Rcl.Areas.SUP.ViewModels;
using SupStockBatch = tHerdBackend.Infra.Models.SupStockBatch;
using SupStockHistory = tHerdBackend.Infra.Models.SupStockHistory;

namespace tHerdBackend.SUP.Rcl.Areas.SUP.Controllers
{
	[Area("SUP")]
	public class StockBatchesController : Controller
	{
		private readonly tHerdDBContext _context;
		private readonly IStockService _stockService;
		private readonly ICurrentUser _me;
		private readonly UserManager<ApplicationUser> _userMgr;
		private readonly ILogger<StockBatchesController> _logger;

		// 列表每頁上限、匯出筆數上限、匯入檔案大小與列數上限
		private const int MaxPageSize = 100;
		private const int MaxExportRows = 10000;
		private const long MaxImportBytes = 2 * 1024 * 1024;
		private const int MaxImportRows = 500;

		public StockBatchesController(
			tHerdDBContext context,
			IStockService stockService,
			ICurrentUser me,
			UserManager<ApplicationUser> userMgr,
			ILogger<StockBatchesController> logger)
		{
			_context = context;
			_stockService = stockService;
			_me = me;
			_userMgr = userMgr;
			_logger = logger;
		}

		// 目前登入者的人員編號；找不到時回 null（呼叫端拒絕操作，不用預設值）
		private async Task<int?> GetCurrentUserNumberIdAsync()
		{
			var userId = _me.Id;
			if (string.IsNullOrEmpty(userId)) return null;
			var user = await _userMgr.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
			return user?.UserNumberId;
		}

		// DataTables 分頁參數：非數字或超出範圍時用預設值，每頁最多 MaxPageSize 筆
		private (int Start, int Length, int SortColumn, string SortDir, string Draw, string Search) ReadDataTablesParams()
		{
			var form = Request.Form;
			int.TryParse(form["start"].FirstOrDefault(), out var start);
			if (!int.TryParse(form["length"].FirstOrDefault(), out var length) || length <= 0 || length > MaxPageSize)
				length = length <= 0 ? 10 : MaxPageSize;
			int.TryParse(form["order[0][column]"].FirstOrDefault(), out var sortColumn);
			var sortDir = form["order[0][dir]"].FirstOrDefault() == "desc" ? "desc" : "asc";
			int.TryParse(form["draw"].FirstOrDefault(), out var draw);
			var search = (form["search[value]"].FirstOrDefault() ?? "").Trim();
			if (search.Length > 100) search = search[..100];
			return (Math.Max(start, 0), length, sortColumn, sortDir, draw.ToString(), search);
		}

		// GET: /SUP/StockBatches/Index
		[HttpGet]
		public IActionResult Index()
		{
			return View();
		}

		// POST: /SUP/StockBatches/IndexJson
		[HttpPost("SUP/StockBatches/IndexJson")]
		public async Task<IActionResult> IndexJson(
			[FromForm] string? supplierId = null,
			[FromForm] string? expireFilter = null,
			[FromForm] string? startDate = null,
			[FromForm] string? endDate = null)
		{
			try
			{
				// 從 DataTables POST 取得參數（每頁最多 MaxPageSize 筆）
				var (start, length, sortColumnIndex, sortDirection, draw, searchValue) = ReadDataTablesParams();

				// 建立 join 查詢（SupStockBatches → Prod_ProductSku → ProdProducts → SupBrands）
				var query = from sb in _context.SupStockBatches
							join sku in _context.ProdProductSkus on sb.SkuId equals sku.SkuId
							join p in _context.ProdProducts on sku.ProductId equals p.ProductId
							join b in _context.SupBrands on p.BrandId equals b.BrandId
							select new
							{
								b.SupplierId,

								sb.StockBatchId,
								skuId = sku.SkuId,
								sku.SkuCode,
								sb.BatchNumber,
								sb.ExpireDate,
								sb.Qty,
								sku.SafetyStockQty,
								sku.ReorderPoint,
								//sb.IsSellable,
								p.IsPublished,

								sb.CreatedDate, // <-- 用來排序 BatchNumber 的日期部分
								sb.RevisedDate,
								// 非 null 排序欄位
								SortDate = sb.RevisedDate ?? sb.CreatedDate,

								// 展開要的
								p.ProductName,
								b.BrandName,
								b.BrandCode,

								// SKU 總庫存
								TotalStock = sku.StockQty,

								// SKU 顏色狀態
								BatchStockStatus = sku.StockQty < sku.SafetyStockQty ? "danger" :
									(sku.StockQty >= sku.SafetyStockQty && sku.StockQty < sku.ReorderPoint ? "low" : "normal"),

								// 批次庫存顏色狀態
								// SKU總庫存量 X，安全庫存 Y，再訂購點 Z
								// 後端 BatchStockStatus
								//BatchStockStatus = sku.StockQty < sku.SafetyStockQty ? "danger" :
								//   (sku.StockQty >= sku.SafetyStockQty && sku.StockQty < sku.ReorderPoint ? "low" : "normal"),

								// 規格陣列 群組 + 規格選項
								Specifications = sb.Sku.SpecificationOptions
									.OrderBy(o => o.OrderSeq)
									.Select(o => new
									{
										GroupName = o.SpecificationConfig.GroupName,  // 群組名稱
										OptionName = o.OptionName                     // 選項名稱
									})
									.ToArray()
							};

				// 如果有傳 SupplierId，就過濾對應品牌
				if (!string.IsNullOrEmpty(supplierId) && int.TryParse(supplierId, out int sId))
				{
					query = query.Where(x => x.SupplierId == sId);
				}

				// 到期日篩選
				var today = DateTime.Today;

				if (!string.IsNullOrEmpty(expireFilter))
				{
					switch (expireFilter)
					{
						case "valid":
							query = query.Where(x => !x.ExpireDate.HasValue || x.ExpireDate.Value.Date >= today);
							break;
						case "expired":
							query = query.Where(x => x.ExpireDate.HasValue && x.ExpireDate.Value.Date < today);
							break;
					}
				}

				// 建立日期篩選
				if (DateTime.TryParse(startDate, out var sDate))
				{
					query = query.Where(x => x.CreatedDate >= sDate);
				}
				if (DateTime.TryParse(endDate, out var eDate))
				{
					// 包含當天整天
					var endOfDay = eDate.AddDays(1);
					query = query.Where(x => x.CreatedDate < endOfDay);
				}

				// 搜尋功能
				if (!string.IsNullOrEmpty(searchValue))
				{
					query = query.Where(s =>
						EF.Functions.Like(s.SkuCode, $"%{searchValue}%") ||
						EF.Functions.Like(s.BatchNumber, $"%{searchValue}%") ||
						EF.Functions.Like(s.ProductName, $"%{searchValue}%") ||
						EF.Functions.Like(s.BrandName, $"%{searchValue}%") ||
						EF.Functions.Like(s.BrandCode, $"%{searchValue}%")
					);
				}

				var totalRecords = await query.CountAsync();

				// 欄位索引排序
				query = sortColumnIndex switch
				{
					0 => sortDirection == "asc" ? query.OrderBy(s => s.SortDate)
												: query.OrderByDescending(s => s.SortDate),
					1 => sortDirection == "asc" ? query.OrderBy(s => s.SkuCode) : query.OrderByDescending(s => s.SkuCode),
					2 => sortDirection == "asc" ? query.OrderBy(s => s.BatchNumber) : query.OrderByDescending(s => s.BatchNumber),
					3 => sortDirection == "asc" ? query.OrderBy(s => s.BrandName) : query.OrderByDescending(s => s.BrandName),
					4 => sortDirection == "asc" ? query.OrderBy(s => s.ProductName) : query.OrderByDescending(s => s.ProductName),
					5 => sortDirection == "asc" ? query.OrderBy(s => s.ExpireDate) : query.OrderByDescending(s => s.ExpireDate),
					6 => sortDirection == "asc" ? query.OrderBy(s => s.Qty) : query.OrderByDescending(s => s.Qty),
					7 => sortDirection == "asc" ? query.OrderBy(s => s.ReorderPoint) : query.OrderByDescending(s => s.ReorderPoint),
					8 => sortDirection == "asc" ? query.OrderBy(s => s.SafetyStockQty) : query.OrderByDescending(s => s.SafetyStockQty),
					_ => sortDirection == "asc" ? query.OrderBy(s => s.StockBatchId) : query.OrderByDescending(s => s.StockBatchId),
				};


				// 分頁
				var data = await query
					.Skip(start)
					.Take(length)
					.ToListAsync();

				// 資料傳給前端
				var result = data.Select(d => new
				{
					d.StockBatchId,
					SkuCode = d.SkuCode ?? "",   // 保護 null
					d.skuId,
					d.BatchNumber,
					//d.ExpireDate,
					ExpireDate = d.ExpireDate?.ToString("yyyy-MM-dd"),
					RevisedDate = d.RevisedDate?.ToString("yyyy-MM-dd HH:mm:ss"),
					SortDate = d.RevisedDate ?? d.CreatedDate,
					d.Qty,
					d.SafetyStockQty,  // 保護 null
					d.ReorderPoint,      // 保護 null

					// 展開列需要的
					d.BrandName,
					d.ProductName,

					d.TotalStock,

					// 陣列版規格
					// 將 Specifications 轉成陣列，前端 render 時可用 map
					Specifications = d.Specifications?.Select(s => new
					{
						GroupName = s.GroupName ?? "",
						OptionName = s.OptionName ?? ""
					}).ToArray() ?? Array.Empty<object>(),
					// 新增：允許的操作類型
					AllowedActions = new[] { "ADJUST" }, // 已有批號庫存，只允許手動調整

					CreatedDate = d.CreatedDate.ToString("yyyy-MM-dd HH:mm:ss")

				}).ToList();

				return Json(new
				{
					draw,
					recordsTotal = totalRecords,
					recordsFiltered = totalRecords,
					data = result
				});
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "庫存列表查詢失敗");
				return StatusCode(500, "庫存列表查詢失敗，請稍後再試");
			}
		}

		// GET: /SUP/StockBatches/Create
		[HttpGet]
		public IActionResult Create()
		{
			try
			{
				// 空物件給 Partial View 使用
				var viewModel = new StockBatchContactViewModel();

				ViewBag.FormAction = "Create"; // 告訴 Partial View 這是 Create 動作
											   // return PartialView("Partials/_StockBatchFormPartial", viewModel); // 回傳 Partial View
				return PartialView("~/Areas/SUP/Views/StockBatches/Partials/_StockBatchFormPartial.cshtml", viewModel);
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "載入新增庫存表單失敗");
				return Content("載入表單失敗，請稍後再試");
			}
		}

		/// <summary>
		/// 採購入庫跟手動調整的
		/// </summary>
		// POST: /SUP/StockBatches/CreateStockBatch
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> CreateStockBatch([FromForm] StockBatchContactViewModel vm)
		{
			try
			{
				if (!ModelState.IsValid)
				{
					var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
					return Json(new { success = false, message = "資料格式錯誤", errors });
				}

				var movementType = vm.MovementType;
				if (movementType != "Purchase" && movementType != "Adjust")
					return Json(new { success = false, message = "異動類型只能是採購入庫或手動調整" });

				if (!vm.ManufactureDate.HasValue)
					return Json(new { success = false, message = "請選擇製造日期" });

				int requestedQty = vm.ChangeQty ?? 0;
				if (requestedQty <= 0)
					return Json(new { success = false, message = "異動數量必須大於 0" });

				// 採購入庫一律是增加；手動調整依畫面選擇
				bool isAdd = movementType == "Purchase" || vm.IsAdd;

				var currentUserId = await GetCurrentUserNumberIdAsync();
				if (currentUserId == null)
					return Json(new { success = false, message = "找不到使用者資料" });

				var remark = vm.Remark ?? string.Empty;

				// 增加：建立新批號並入庫（同一個交易，失敗不留空批號）；減少：依 FIFO 從現有批號扣，不建新批號
				var result = isAdd
					? await _stockService.StockInNewBatchAsync(vm.SkuId, requestedQty, movementType, vm.ManufactureDate, currentUserId.Value, remark)
					: await _stockService.AdjustStockAsync(0, vm.SkuId, requestedQty, false, "Adjust", currentUserId.Value, remark);

				if (!result.Success)
					return Json(new { success = false, message = result.Message });

				return Json(new
				{
					success = true,
					batchMovements = result.BatchMovements,
					batchNumber = result.NewBatchNumber,
					appliedChangeQty = result.AdjustedQty,
					totalStockQty = result.TotalStock
				});
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "新增庫存異動失敗 SkuId={SkuId}", vm?.SkuId);
				return Json(new { success = false, message = "庫存異動失敗，請稍後再試" });
			}
		}

		#region 新增庫存表單用 API

		[HttpGet]
		public async Task<IActionResult> GetBrandNameBySupplier(int supplierId)
		{
			var brandNames = await _context.SupBrands
				.Where(b => b.SupplierId == supplierId)
				.Select(b => new
				{
					b.BrandId,
					b.BrandName,
					b.IsActive // 回傳啟用狀態
				})
				.ToListAsync();

			//if (brandNames == null || !brandNames.Any())
			//	return NotFound("找不到對應的品牌");

			return Ok(brandNames);
		}

		// 取得品牌列表
		// [HttpGet("brands")]
		// /Stock/brands
		[HttpGet]
		public async Task<IActionResult> GetBrands()
		{
			var brands = await _context.SupBrands
				//.Where(b => b.IsActive)
				.Select(b => new
				{
					b.BrandId,
					b.BrandName,

					IsSupplierActive = b.Supplier != null ? b.Supplier.IsActive : (bool?)null  // 取得供應商狀態
				})
				.ToListAsync();
			return Ok(brands);
		}

		// 取得商品列表 (依品牌)
		// [HttpGet("brands/{brandId}/products")]
		// /api/brands/{brandId}/products
		[HttpGet]
		public async Task<IActionResult> GetProductsByBrand(int brandId)
		{
			var products = await _context.ProdProducts
				.Where(p => p.BrandId == brandId && p.IsPublished)
				.Select(p => new
				{
					p.ProductId,
					p.ProductName
				})
				.ToListAsync();
			return Ok(products);
		}

		// 取得 SKU 列表 (依產品)
		// [HttpGet("products/{productId}/skus")]
		// /api/products/{productId}/skus
		[HttpGet]
		public async Task<IActionResult> GetSkusByProduct(int productId)
		{
			var skus = await _context.ProdProductSkus
				.Where(sku => sku.ProductId == productId)
				.Select(sku => new
				{
					sku.SkuId,
					sku.SkuCode,
					CurrentStock = sku.StockQty,      // 當前庫存qty
													  //TotalStock = sku.StockQty,        // 這裡改成整個 SKU 的總庫存量
					ExpectedStock = 0,                // 預計庫存，初始為 0，可前端計算
					sku.ReorderPoint,                 // 再訂購點
					sku.SafetyStockQty,               // 安全庫存量
					sku.MaxStockQty,                  // 最大庫存量
					sku.IsAllowBackorder,             // 是否可缺貨預購
					IsSellable = sku.Product.IsPublished, // 從商品表帶入
														  //StockStatus = sku.StockQty <= sku.SafetyStockQty ? "danger" :
														  //	  sku.StockQty <= sku.ReorderPoint ? "low" : "normal"
				})
				.ToListAsync();
			return Ok(skus);
		}

		// 取得 SKU 詳細資訊 (選完 SKU 後自動帶入底下欄位)
		[Route("SUP/StockBatches/GetSkuInfo")]
		[HttpGet]
		public async Task<IActionResult> GetSkuInfo(int skuId)
		{
			var skuInfo = await _context.ProdProductSkus
				.Where(sku => sku.SkuId == skuId && sku.IsActive)
				.Select(sku => new
				{
					sku.SkuId,
					sku.SkuCode,
					CurrentStock = sku.StockQty,      // 批次庫存 qty
													  //TotalStock = sku.StockQty,        // 這裡改成整個 SKU 的總庫存量
					ExpectedStock = 0,                // 預計庫存初始為 0
					sku.ReorderPoint,
					sku.SafetyStockQty,
					sku.MaxStockQty,
					sku.IsAllowBackorder,
					//StockStatus = sku.StockQty <= sku.SafetyStockQty ? "danger" :
					//	sku.StockQty <= sku.ReorderPoint ? "low" : "normal"					
				})
				.FirstOrDefaultAsync();

			if (skuInfo == null)
				return NotFound("找不到 SKU");

			return Ok(skuInfo);
		}

		// 取得異動類型 (僅回傳 Purchase / Adjust)
		// GET: /SUP/StockBatches/GetMovementTypes
		[HttpGet]
		public async Task<IActionResult> GetMovementTypes()
		{
			var allowedTypes = new[] { "Purchase", "Adjust" };

			var codes = await _context.SysCodes
				.Where(c => c.ModuleId == "SUP" && c.CodeId == "01" && c.IsActive && allowedTypes.Contains(c.CodeNo))
				.Select(c => new
				{
					Value = c.CodeNo,    // Purchase / Adjust
					Text = c.CodeDesc    // 採購入庫 / 手動調整
				})
				.ToListAsync();

			return Ok(codes);
		}

		#endregion

		// POST： /SUP/StockBatches/GetAllStockHistory
		[HttpPost("SUP/StockBatches/GetAllStockHistory")]
		public async Task<IActionResult> GetAllStockHistory(
			[FromForm] string? supplierId = null,
			[FromForm] string? expireFilter = null,
			[FromForm] string? startDate = null,
			[FromForm] string? endDate = null)
		{
			// 1. DataTables 參數（每頁最多 MaxPageSize 筆）
			var (start, length, sortColumnIndex, sortDirection, draw, searchValue) = ReadDataTablesParams();

			try
			{
				// 2. 基本查詢（join 相關表）
				var query = from h in _context.SupStockHistories
							join sb in _context.SupStockBatches on h.StockBatchId equals sb.StockBatchId
							join sku in _context.ProdProductSkus on sb.SkuId equals sku.SkuId
							join p in _context.ProdProducts on sku.ProductId equals p.ProductId
							join b in _context.SupBrands on p.BrandId equals b.BrandId
							select new
							{
								h.StockHistoryId,
								sb.StockBatchId,
								sku.SkuCode,
								sb.BatchNumber,
								b.BrandName,
								sb.ExpireDate,
								h.ChangeType,
								h.BeforeQty,
								h.ChangeQty,
								h.AfterQty,
								h.RevisedDate,
								h.Reviser,
								b.BrandCode,
								b.SupplierId
							};

				// 3. 篩選供應商
				if (!string.IsNullOrEmpty(supplierId) && int.TryParse(supplierId, out int sId))
				{
					query = query.Where(x => x.SupplierId == sId);
				}

				// 4. 到期日篩選
				if (!string.IsNullOrEmpty(expireFilter))
				{
					var today = DateTime.Today;
					if (expireFilter == "valid")
						query = query.Where(x => !x.ExpireDate.HasValue || x.ExpireDate.Value.Date >= today);
					else if (expireFilter == "expired")
						query = query.Where(x => x.ExpireDate.HasValue && x.ExpireDate.Value.Date < today);
				}

				// RevisedDate 篩選
				if (DateTime.TryParse(startDate, out var sDate))
				{
					query = query.Where(x => x.RevisedDate >= sDate);
				}
				if (DateTime.TryParse(endDate, out var eDate))
				{
					// 包含當天整天
					var endOfDay = eDate.AddDays(1);
					query = query.Where(x => x.RevisedDate < endOfDay);
				}

				// 5. 搜尋
				if (!string.IsNullOrEmpty(searchValue))
				{
					query = query.Where(x =>
						EF.Functions.Like(x.SkuCode, $"%{searchValue}%") ||
						EF.Functions.Like(x.BrandName, $"%{searchValue}%") ||
						EF.Functions.Like(x.BatchNumber, $"%{searchValue}%") ||
						EF.Functions.Like(x.ChangeType, $"%{searchValue}%") ||
						EF.Functions.Like((x.Reviser.HasValue ? x.Reviser.Value.ToString() : ""), $"%{searchValue}%")
					);
				}

				var totalRecords = await query.CountAsync();

				// 6. 排序
				query = sortColumnIndex switch
				{
					0 => sortDirection == "asc" ? query.OrderBy(x => x.SkuCode) : query.OrderByDescending(x => x.SkuCode),
					1 => sortDirection == "asc" ? query.OrderBy(x => x.BatchNumber) : query.OrderByDescending(x => x.BatchNumber),
					2 => sortDirection == "asc" ? query.OrderBy(x => x.ExpireDate) : query.OrderByDescending(x => x.ExpireDate),
					3 => sortDirection == "asc" ? query.OrderBy(x => x.ChangeType) : query.OrderByDescending(x => x.ChangeType),
					4 => sortDirection == "asc" ? query.OrderBy(x => x.BeforeQty) : query.OrderByDescending(x => x.BeforeQty),
					5 => sortDirection == "asc" ? query.OrderBy(x => x.ChangeQty) : query.OrderByDescending(x => x.ChangeQty),
					6 => sortDirection == "asc" ? query.OrderBy(x => x.AfterQty) : query.OrderByDescending(x => x.AfterQty),
					7 => sortDirection == "asc" ? query.OrderBy(x => x.RevisedDate) : query.OrderByDescending(x => x.RevisedDate),
					8 => sortDirection == "asc" ? query.OrderBy(x => x.Reviser) : query.OrderByDescending(x => x.Reviser),
					_ => sortDirection == "asc" ? query.OrderBy(x => x.StockHistoryId) : query.OrderByDescending(x => x.StockHistoryId),
				};

				// 7. 分頁
				var data = await query.Skip(start).Take(length).ToListAsync();

				// 8. 回傳 JSON
				return Json(new
				{
					draw,
					recordsTotal = totalRecords,
					recordsFiltered = totalRecords,
					data
				});
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "查詢庫存異動紀錄失敗");
				return StatusCode(500, new { success = false, message = "查詢庫存異動紀錄失敗，請稍後再試" });
			}
		}

		// GET: /SUP/StockBatches/Edit/5
		[HttpGet]
		public async Task<IActionResult> Edit(int id)
		{
			try
			{
				// 取得該批號資料
				var stockBatchWithInfo = await (
					from sb in _context.SupStockBatches
					join sku in _context.ProdProductSkus on sb.SkuId equals sku.SkuId
					join prod in _context.ProdProducts on sku.ProductId equals prod.ProductId
					join brand in _context.SupBrands on prod.BrandId equals brand.BrandId
					where sb.StockBatchId == id
					select new StockBatchEditDto
					{
						StockBatchId = sb.StockBatchId,
						BrandName = brand.BrandName,
						ProductName = prod.ProductName,
						SkuCode = sku.SkuCode,
						ManufactureDate = sb.ManufactureDate,
						CurrentQty = sb.Qty,
						MaxStockQty = sku.MaxStockQty,
						IsAdd = true, // 預設為增加
					}
				).FirstOrDefaultAsync();


				if (stockBatchWithInfo == null)
					return NotFound();

				// 取得該批號在 SUP_StockHistory 的最後一次備註
				var lastRemark = await _context.SupStockHistories
					.Where(h => h.StockBatchId == id)
					.OrderByDescending(h => h.RevisedDate)
					.Select(h => h.Remark)
					.FirstOrDefaultAsync();

				stockBatchWithInfo.Remark = lastRemark ?? "";

				// 回傳 PartialView
				return PartialView("~/Areas/SUP/Views/StockBatches/Partials/_StockBatchEditPartial.cshtml", stockBatchWithInfo);
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "載入批號編輯失敗 StockBatchId={Id}", id);
				return StatusCode(500, "發生內部錯誤");
			}
		}

		public class StockBatchUpdateDto
		{
			public int ChangeQty { get; set; }
			public bool IsAdd { get; set; }
			public string? Remark { get; set; }
		}

		// POST: /SUP/StockBatches/Update
		// 調整指定批號的庫存（增加或減少都只動這個批號），走庫存服務：鎖 SKU、檢查上下限、寫異動紀錄
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<JsonResult> Update(int id, StockBatchUpdateDto dto)
		{
			try
			{
				if (dto == null || dto.ChangeQty <= 0)
					return Json(new { success = false, message = "異動數量必須大於 0" });

				var currentUserId = await GetCurrentUserNumberIdAsync();
				if (currentUserId == null)
					return Json(new { success = false, message = "找不到使用者資料" });

				var result = await _stockService.AdjustBatchAsync(id, dto.ChangeQty, dto.IsAdd, currentUserId.Value, dto.Remark ?? string.Empty);
				if (!result.Success)
					return Json(new { success = false, message = result.Message });

				return Json(new { success = true, totalStockQty = result.TotalStock });
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "批號庫存調整失敗 StockBatchId={Id}", id);
				return Json(new { success = false, message = "批號庫存調整失敗，請稍後再試" });
			}
		}

		// GET: /SUP/StockBatches/Remark/5
		[HttpGet]
		public async Task<JsonResult> Remark(int id)
		{
			var stockBatch = await (
				from sb in _context.SupStockBatches
				join sku in _context.ProdProductSkus on sb.SkuId equals sku.SkuId
				join prod in _context.ProdProducts on sku.ProductId equals prod.ProductId
				join brand in _context.SupBrands on prod.BrandId equals brand.BrandId
				where sb.StockBatchId == id
				select new
				{
					sb.StockBatchId,
					sb.BatchNumber,
					brand.BrandName,
					prod.ProductName,
					sku.SkuCode,
					sb.ManufactureDate,
					CurrentQty = sb.Qty
				}
			).FirstOrDefaultAsync();

			if (stockBatch == null)
				return Json(new { success = false, message = "找不到批號資料" });

			// 取得最後一次異動（包含 StockHistoryId）
			var lastHistory = await _context.SupStockHistories
				.Where(h => h.StockBatchId == id)
				.OrderByDescending(h => h.RevisedDate)
				.Select(h => new { h.StockHistoryId, h.Remark })
				.FirstOrDefaultAsync();

			return Json(new
			{
				success = true,
				data = new
				{
					stockBatch.StockBatchId,
					stockBatch.BatchNumber,
					stockBatch.BrandName,
					stockBatch.ProductName,
					stockBatch.SkuCode,
					stockBatch.ManufactureDate,
					stockBatch.CurrentQty,
					Remark = lastHistory?.Remark ?? "",
					lastHistory?.StockHistoryId
				}
			});
		}

		// POST: /SUP/StockBatches/UpdateHistoryRemark
		// 只改備註；異動紀錄的時間與人員是稽核資料，不覆寫
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<JsonResult> UpdateHistoryRemark(StockHistoryRemarkDto dto)
		{
			try
			{
				if (dto == null || dto.StockHistoryId <= 0)
					return Json(new { success = false, message = "找不到該異動紀錄" });

				var remark = dto.Remark?.Trim() ?? string.Empty;
				if (remark.Length > 500)
					return Json(new { success = false, message = "備註最多 500 字" });

				var history = await _context.SupStockHistories.FindAsync(dto.StockHistoryId);
				if (history == null)
					return Json(new { success = false, message = "找不到該異動紀錄" });

				history.Remark = remark;
				await _context.SaveChangesAsync();

				return Json(new { success = true, stockHistoryId = history.StockHistoryId });
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "修改異動備註失敗 StockHistoryId={Id}", dto?.StockHistoryId);
				return Json(new { success = false, message = "修改備註失敗，請稍後再試" });
			}
		}

		private bool SupStockBatchExists(int id)
		{
			return _context.SupStockBatches.Any(e => e.StockBatchId == id);
		}

		#region 匯入功能

		// EPPlus 8 需要宣告授權；本專案為非商業用途
		private const string EpplusLicenseName = "tHerd";

		// 匯入的每一列：建新批號採購入庫。SKU 一次查完，每列各自一個交易（某列失敗不影響其他列）
		private async Task<(List<(int Row, string Message)> Ok, List<(int Row, string Message)> Fail)> ImportRowsAsync(
			List<(int Row, string SkuCode, int Qty, DateTime? MfgDate, string Remark)> list,
			List<(int Row, string Message)> failResults)
		{
			var successResults = new List<(int Row, string Message)>();
			if (list.Count == 0)
				return (successResults, failResults);

			var currentUserId = await GetCurrentUserNumberIdAsync();
			if (currentUserId == null)
			{
				failResults.Add((0, "找不到使用者資料，全部未匯入"));
				return (successResults, failResults);
			}

			var codes = list.Select(x => x.SkuCode).Distinct().ToList();
			var skuIds = await _context.ProdProductSkus.AsNoTracking()
				.Where(s => codes.Contains(s.SkuCode))
				.Select(s => new { s.SkuCode, s.SkuId })
				.ToDictionaryAsync(s => s.SkuCode, s => s.SkuId);

			foreach (var item in list)
			{
				if (!skuIds.TryGetValue(item.SkuCode, out var skuId))
				{
					failResults.Add((item.Row, $"第 {item.Row} 列找不到 SKU：{item.SkuCode}"));
					continue;
				}

				try
				{
					var result = await _stockService.StockInNewBatchAsync(
						skuId, item.Qty, "Purchase", item.MfgDate, currentUserId.Value,
						string.IsNullOrWhiteSpace(item.Remark) ? "Import" : item.Remark);

					if (!result.Success)
						failResults.Add((item.Row, $"第 {item.Row} 列匯入失敗。SkuCode：{item.SkuCode}，原因：{result.Message}"));
					else
						successResults.Add((item.Row, $"第 {item.Row} 列匯入成功。SkuCode：{item.SkuCode}，數量：{result.AdjustedQty}，批號：{result.NewBatchNumber}"));
				}
				catch (Exception ex)
				{
					_logger.LogError(ex, "匯入第 {Row} 列失敗 SkuCode={SkuCode}", item.Row, item.SkuCode);
					failResults.Add((item.Row, $"第 {item.Row} 列匯入失敗，請稍後再試"));
				}
			}

			return (successResults, failResults);
		}

		private static List<string> BuildImportMessages(List<(int Row, string Message)> ok, List<(int Row, string Message)> fail)
		{
			var messages = new List<string>();
			if (ok.Any())
			{
				messages.Add("----匯入成功----");
				messages.AddRange(ok.OrderBy(r => r.Row).Select(r => r.Message));
			}
			if (fail.Any())
			{
				messages.Add("----匯入失敗----");
				messages.AddRange(fail.OrderBy(r => r.Row).Select(r => r.Message));
			}
			return messages;
		}

		private string? CheckImportFile(IFormFile? file, string ext)
		{
			if (file == null || file.Length == 0)
				return "沒有收到檔案，請選擇檔案";
			if (file.Length > MaxImportBytes)
				return $"檔案不可超過 {MaxImportBytes / 1024 / 1024} MB";
			if (!string.Equals(Path.GetExtension(file.FileName), ext, StringComparison.OrdinalIgnoreCase))
				return $"請上傳 {ext} 檔";
			return null;
		}

		// 下載匯入範例(.xlsx)
		// GET: /SUP/StockBatches/DownloadStockBatchTemplateExcel
		[HttpGet]
		public IActionResult DownloadStockBatchTemplateExcel()
		{
			ExcelPackage.License.SetNonCommercialOrganization(EpplusLicenseName);

			using var package = new ExcelPackage();
			var ws = package.Workbook.Worksheets.Add("StockBatchTemplate");

			// 表頭
			ws.Cells[1, 1].Value = "SkuCode (必填)";
			ws.Cells[1, 2].Value = "數量 (必填)";
			ws.Cells[1, 3].Value = "製造日期 (可選)";
			ws.Cells[1, 4].Value = "備註 (可選)";

			// 設定表頭樣式
			using (var range = ws.Cells[1, 1, 1, 4])
			{
				range.Style.Font.Bold = true;
				range.Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Center;
			}

			// 調整欄寬
			ws.Column(1).Width = 25; // SkuCode
			ws.Column(2).Width = 15; // Qty
			ws.Column(3).Width = 20; // MfgDate
			ws.Column(4).Width = 15; // Remark
			ws.Column(5).Width = 25;

			// 範例資料
			ws.Cells[2, 1].Value = "AN-Y-P1180-0002-M";
			ws.Cells[2, 2].Value = 20;
			ws.Cells[2, 3].Value = DateTime.Today;
			ws.Cells[2, 3].Style.Numberformat.Format = "yyyy/MM/dd"; // 設定為日期格式
			ws.Cells[2, 4].Value = "Import";
			ws.Cells[2, 5].Value = "←為範例，請勿刪除";

			var stream = new MemoryStream();
			package.SaveAs(stream);
			stream.Position = 0;

			// 回傳檔案
			return File(
				stream.ToArray(),
				"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
				"StockBatchTemplate.xlsx"
			);
		}

		// 下載匯入範例(.csv)
		// GET: /SUP/StockBatches/DownloadStockBatchTemplateCsv
		[HttpGet]
		public IActionResult DownloadStockBatchTemplateCsv()
		{
			var sb = new StringBuilder();

			// 表頭
			sb.AppendLine("SkuCode (必填),數量 (必填),製造日期 (可選),備註 (可選),說明");

			// 範例資料
			sb.AppendLine($"AN-Y-P1180-0002-M,20,{DateTime.Today:yyyy/MM/dd},Import,←為範例，請勿刪除");

			// UTF-8 + BOM
			var bytes = Encoding.UTF8.GetPreamble()
						.Concat(Encoding.UTF8.GetBytes(sb.ToString()))
						.ToArray();

			return File(bytes, "text/csv", "StockBatchTemplate.csv");
		}


		// 匯入檔案上傳
		// 新增批次與異動紀錄
		// 回傳每筆成功或失敗訊息
		// POST: /SUP/StockBatches/ImportStockBatchExcel
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ImportStockBatchExcel(IFormFile file)
		{
			var fileError = CheckImportFile(file, ".xlsx");
			if (fileError != null)
				return Json(new { success = false, message = fileError });

			ExcelPackage.License.SetNonCommercialOrganization(EpplusLicenseName);

			var list = new List<(int Row, string SkuCode, int Qty, DateTime? MfgDate, string Remark)>();
			var failResults = new List<(int Row, string Message)>();

			try
			{
				using (var stream = new MemoryStream())
				{
					await file.CopyToAsync(stream);
					using var package = new ExcelPackage(stream);
					var ws = package.Workbook.Worksheets.FirstOrDefault();
					if (ws == null || ws.Dimension == null)
						return Json(new { success = false, message = "Excel 沒有資料" });

					int startRow = 3; // 第一列標題，第二列範例
					int endRow = ws.Dimension.End.Row;
					if (endRow - startRow + 1 > MaxImportRows)
						return Json(new { success = false, message = $"一次最多匯入 {MaxImportRows} 列" });

					for (int row = startRow; row <= endRow; row++)
					{
						bool isEmpty = true;
						for (int col = 1; col <= 4; col++)
						{
							if (!string.IsNullOrWhiteSpace(ws.Cells[row, col]?.Text))
							{
								isEmpty = false;
								break;
							}
						}
						if (isEmpty)
							continue;

						var parsed = ParseImportRow(row, ws.Cells[row, 1].Text, ws.Cells[row, 2].Text, ws.Cells[row, 3]?.Text, ws.Cells[row, 4]?.Text);
						if (parsed.Error != null) failResults.Add((row, parsed.Error));
						else list.Add((row, parsed.SkuCode, parsed.Qty, parsed.MfgDate, parsed.Remark));
					}
				}

				var (ok, fail) = await ImportRowsAsync(list, failResults);
				return Json(new { success = true, messages = BuildImportMessages(ok, fail) });
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "Excel 匯入失敗");
				return Json(new { success = false, message = "匯入失敗，請確認檔案格式" });
			}
		}

		private static (string SkuCode, int Qty, DateTime? MfgDate, string Remark, string? Error) ParseImportRow(
			int row, string? skuText, string? qtyText, string? mfgText, string? remarkText)
		{
			var skuCode = (skuText ?? "").Trim();
			var qtyOk = int.TryParse((qtyText ?? "").Trim(), out var qty);
			DateTime? mfgDate = DateTime.TryParse(mfgText?.Trim(), out var dt) ? dt.Date : null;
			var remark = (remarkText ?? "").Trim();

			if (string.IsNullOrEmpty(skuCode) || !qtyOk || qty <= 0)
				return (skuCode, 0, null, remark, $"第 {row} 列資料格式錯誤，必須同時填寫 SkuCode 與大於 0 的數量");
			if (skuCode.Length > 50)
				return (skuCode, 0, null, remark, $"第 {row} 列 SkuCode 過長");
			if (!string.IsNullOrWhiteSpace(mfgText) && mfgDate == null)
				return (skuCode, 0, null, remark, $"第 {row} 列製造日期格式錯誤");
			if (remark.Length > 500)
				return (skuCode, 0, null, remark, $"第 {row} 列備註最多 500 字");
			return (skuCode, qty, mfgDate, remark, null);
		}

		// POST: /SUP/StockBatches/ImportStockBatchCsv
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ImportStockBatchCsv(IFormFile file)
		{
			var fileError = CheckImportFile(file, ".csv");
			if (fileError != null)
				return Json(new { success = false, message = fileError });

			var list = new List<(int Row, string SkuCode, int Qty, DateTime? MfgDate, string Remark)>();
			var failResults = new List<(int Row, string Message)>();

			try
			{
				using (var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8))
				{
					int row = 0;
					while (!reader.EndOfStream)
					{
						row++;
						var line = await reader.ReadLineAsync();
						if (row <= 2 || string.IsNullOrWhiteSpace(line))
							continue; // 第一列是表頭，第二列是範例

						if (row - 2 > MaxImportRows)
							return Json(new { success = false, message = $"一次最多匯入 {MaxImportRows} 列" });

						var columns = line.Split(',');
						var parsed = ParseImportRow(row,
							columns.Length > 0 ? columns[0] : null,
							columns.Length > 1 ? columns[1] : null,
							columns.Length > 2 ? columns[2] : null,
							columns.Length > 3 ? columns[3] : null);
						if (parsed.Error != null) failResults.Add((row, parsed.Error));
						else list.Add((row, parsed.SkuCode, parsed.Qty, parsed.MfgDate, parsed.Remark));
					}
				}

				var (ok, fail) = await ImportRowsAsync(list, failResults);
				return Json(new { success = true, messages = BuildImportMessages(ok, fail) });
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "CSV 匯入失敗");
				return Json(new { success = false, message = "匯入失敗，請確認檔案格式" });
			}
		}


		#endregion

		#region 匯出功能
		[HttpGet]
		public async Task<IActionResult> ExportStockFiltered(
			string? searchValue = null,
			string? startDate = null,
			string? endDate = null,
			string? expireFilter = null,
			string type = "csv")
		{
			var query = from sb in _context.SupStockBatches
						join sku in _context.ProdProductSkus on sb.SkuId equals sku.SkuId
						join p in _context.ProdProducts on sku.ProductId equals p.ProductId
						join b in _context.SupBrands on p.BrandId equals b.BrandId
						select new
						{
							sb.StockBatchId,
							SKU = sku.SkuCode,
							sb.BatchNumber,
							p.ProductName,
							b.BrandName,
							b.BrandCode,
							sb.Qty,
							sb.ExpireDate,
							sb.ManufactureDate,
							sb.CreatedDate
						};

			var today = DateTime.Today;

			// 到期日篩選
			if (!string.IsNullOrEmpty(expireFilter))
			{
				switch (expireFilter)
				{
					case "valid":
						query = query.Where(x => !x.ExpireDate.HasValue || x.ExpireDate.Value.Date >= today);
						break;
					case "expired":
						query = query.Where(x => x.ExpireDate.HasValue && x.ExpireDate.Value.Date < today);
						break;
				}
			}

			// 建立日期篩選
			if (DateTime.TryParse(startDate, out var sDate))
				query = query.Where(x => x.CreatedDate >= sDate);

			if (DateTime.TryParse(endDate, out var eDate))
			{
				var endOfDay = eDate.AddDays(1);
				query = query.Where(x => x.CreatedDate < endOfDay);
			}

			// 全局搜尋
			if (!string.IsNullOrEmpty(searchValue))
			{
				query = query.Where(s =>
					EF.Functions.Like(s.SKU, $"%{searchValue}%") ||
					EF.Functions.Like(s.BatchNumber, $"%{searchValue}%") ||
					EF.Functions.Like(s.ProductName, $"%{searchValue}%") ||
					EF.Functions.Like(s.BrandName, $"%{searchValue}%") ||
					EF.Functions.Like(s.BrandCode, $"%{searchValue}%")
				);
			}

			var data = await query.OrderBy(x => x.StockBatchId).Take(MaxExportRows).ToListAsync();

			return (type ?? "").ToLower() switch
			{
				"csv" => ExportCsv(data, "StockBatch"),
				"excel" => ExportExcel(data, "StockBatch"),
				"pdf" => await ExportPdf(
					searchValue ?? string.Empty,
					startDate ?? string.Empty,
					endDate ?? string.Empty,
					expireFilter ?? string.Empty
				), // 傳搜尋與篩選條件
				_ => BadRequest("未知匯出類型")
			};
		}

		[HttpGet]
		public async Task<IActionResult> ExportHistoryFiltered(
			string? searchValue = null,
			string? startDate = null,
			string? endDate = null,
			string? expireFilter = null,
			string type = "csv")
		{
			var query = from h in _context.SupStockHistories
						join sb in _context.SupStockBatches on h.StockBatchId equals sb.StockBatchId
						join sku in _context.ProdProductSkus on sb.SkuId equals sku.SkuId
						join p in _context.ProdProducts on sku.ProductId equals p.ProductId
						join b in _context.SupBrands on p.BrandId equals b.BrandId
						select new
						{
							h.StockHistoryId,
							sku.SkuCode,
							sb.BatchNumber,
							p.ProductName,
							b.BrandName,
							sb.ExpireDate,
							h.ChangeQty,
							h.ChangeType,
							h.RevisedDate,
						};

			var today = DateTime.Today;

			// 過期與否
			if (!string.IsNullOrEmpty(expireFilter))
			{
				switch (expireFilter)
				{
					case "valid":
						query = query.Where(x => !x.ExpireDate.HasValue || x.ExpireDate.Value.Date >= today);
						break;
					case "expired":
						query = query.Where(x => x.ExpireDate.HasValue && x.ExpireDate.Value.Date < today);
						break;
				}
			}

			// 最後異動日期篩選
			if (DateTime.TryParse(startDate, out var sDate))
				query = query.Where(x => x.RevisedDate >= sDate);

			if (DateTime.TryParse(endDate, out var eDate))
			{
				var endOfDay = eDate.AddDays(1);
				query = query.Where(x => x.RevisedDate < endOfDay);
			}

			// 全局搜尋
			if (!string.IsNullOrEmpty(searchValue))
			{
				query = query.Where(s =>
					EF.Functions.Like(s.SkuCode, $"%{searchValue}%") ||
					EF.Functions.Like(s.BatchNumber, $"%{searchValue}%") ||
					EF.Functions.Like(s.ProductName, $"%{searchValue}%") ||
					EF.Functions.Like(s.BrandName, $"%{searchValue}%")
				);
			}

			var data = await query.OrderBy(x => x.StockHistoryId).Take(MaxExportRows).ToListAsync();

			return (type ?? "").ToLower() switch
			{
				"csv" => ExportCsv(data, "StockHistory"),
				"excel" => ExportExcel(data, "StockHistory"),
				"pdf" => await ExportHistoryPdf(
					searchValue ?? string.Empty,
					startDate ?? string.Empty,
					endDate ?? string.Empty,
					expireFilter ?? string.Empty
				), // 傳搜尋與篩選條件
				_ => BadRequest("未知匯出類型")
			};
		}
		#endregion

		#region 匯出API (CSV/Excel/PDF)
		private IActionResult ExportCsv(IEnumerable<dynamic> data, string fileName)
		{
			var sb = new StringBuilder();
			using (var writer = new StringWriter(sb))
			using (var csv = new CsvHelper.CsvWriter(writer, CultureInfo.InvariantCulture))
				csv.WriteRecords(data);

			var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
			return File(bytes, "text/csv", fileName + ".csv");
		}

		private IActionResult ExportExcel(IEnumerable<dynamic> data, string fileName)
		{
			using var workbook = new ClosedXML.Excel.XLWorkbook();
			var ws = workbook.Worksheets.Add(fileName);
			ws.Cell(1, 1).InsertTable(data);
			using var ms = new MemoryStream();
			workbook.SaveAs(ms);
			return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName + ".xlsx");
		}

		private static PdfFont GetChineseFont()
		{
			string[] fontPaths = new[]
			{
			@"C:\Windows\Fonts\msjhlui.ttc,0",
			@"C:\Windows\Fonts\msjh.ttc,0",
			@"C:\Windows\Fonts\msjh.ttf"
		};

			foreach (var path in fontPaths)
			{
				try
				{
					return PdfFontFactory.CreateFont(path, PdfEncodings.IDENTITY_H, PdfFontFactory.EmbeddingStrategy.FORCE_EMBEDDED);
				}
				catch
				{
					// 無法載入就繼續下一個
				}
			}

			// 都失敗時用預設字型
			return PdfFontFactory.CreateFont(StandardFonts.HELVETICA);
		}

		private async Task<IActionResult> ExportPdf(string searchValue, string startDate, string endDate, string expireFilter)
		{
			// 1️ 取得資料，套用 DataTables 篩選
			var query = from sb in _context.SupStockBatches
						join sku in _context.ProdProductSkus on sb.SkuId equals sku.SkuId
						join p in _context.ProdProducts on sku.ProductId equals p.ProductId
						join b in _context.SupBrands on p.BrandId equals b.BrandId
						select new
						{
							sb.StockBatchId,
							sku.SkuCode,
							sb.BatchNumber,
							p.ProductName,
							b.BrandName,
							sb.ExpireDate,
							sb.Qty,
							sb.CreatedDate
						};

			var today = DateTime.Today;

			if (!string.IsNullOrEmpty(expireFilter))
			{
				switch (expireFilter)
				{
					case "valid":
						query = query.Where(x => !x.ExpireDate.HasValue || x.ExpireDate.Value.Date >= today);
						break;
					case "expired":
						query = query.Where(x => x.ExpireDate.HasValue && x.ExpireDate.Value.Date < today);
						break;
				}
			}

			// 建立日期篩選
			if (DateTime.TryParse(startDate, out var sDate))
				query = query.Where(x => x.CreatedDate >= sDate);

			if (DateTime.TryParse(endDate, out var eDate))
			{
				var endOfDay = eDate.AddDays(1);
				query = query.Where(x => x.CreatedDate < endOfDay);
			}

			// 全局搜尋
			if (!string.IsNullOrEmpty(searchValue))
			{
				query = query.Where(x =>
					EF.Functions.Like(x.SkuCode, $"%{searchValue}%") ||
					EF.Functions.Like(x.BatchNumber, $"%{searchValue}%") ||
					EF.Functions.Like(x.ProductName, $"%{searchValue}%") ||
					EF.Functions.Like(x.BrandName, $"%{searchValue}%")
				);
			}

			var data = await query
				.OrderBy(x => x.StockBatchId)
				.Take(MaxExportRows)
				.Select(x => new
				{
					x.SkuCode,
					x.BatchNumber,
					x.BrandName,
					x.ProductName,
					x.ExpireDate,
					x.Qty
				})
				.ToListAsync();

			// 2️ 匯出 PDF
			if (!data.Any())
				return Content("沒有資料可匯出");

			// 建立 PDF
			using var ms = new MemoryStream();
			var writer = new PdfWriter(ms);
			var pdf = new PdfDocument(writer);

			// 設為橫向
			var doc = new Document(pdf, iText.Kernel.Geom.PageSize.A4.Rotate());
			var font = GetChineseFont();

			// 指定欄位順序與名稱
			var columns = new[]
			{
				new { Title = "SKU", Func = (Func<dynamic, string>)(x => x.SkuCode) },
				new { Title = "批號", Func = (Func<dynamic, string>)(x => x.BatchNumber) },
				new { Title = "品牌名", Func = (Func<dynamic, string>)(x => x.BrandName) },
				new { Title = "商品名稱", Func = (Func<dynamic, string>)(x => x.ProductName) },
				new { Title = "到期日", Func = (Func<dynamic, string>)(x => x.ExpireDate.HasValue ? x.ExpireDate.Value.ToString("yyyy-MM-dd") : "無") },
				new { Title = "批次庫存量", Func = (Func<dynamic, string>)(x => x.Qty.ToString()) }
			};

			var table = new iText.Layout.Element.Table(columns.Length).UseAllAvailableWidth();

			// 表頭
			foreach (var col in columns)
			{
				table.AddHeaderCell(new iText.Layout.Element.Cell().Add(new Paragraph(col.Title).SetFont(font).SetFontSize(10)));
			}

			// 資料列
			foreach (var row in data)
			{
				if (row == null) continue;

				table.AddCell(new iText.Layout.Element.Cell().Add(new Paragraph(row.SkuCode ?? "").SetFont(font).SetFontSize(10)));
				table.AddCell(new iText.Layout.Element.Cell().Add(new Paragraph(row.BatchNumber ?? "").SetFont(font).SetFontSize(10)));
				table.AddCell(new iText.Layout.Element.Cell().Add(new Paragraph(row.BrandName ?? "").SetFont(font).SetFontSize(10)));
				table.AddCell(new iText.Layout.Element.Cell().Add(new Paragraph(row.ProductName ?? "").SetFont(font).SetFontSize(10)));
				table.AddCell(new iText.Layout.Element.Cell().Add(new Paragraph(row.ExpireDate?.ToString("yyyy-MM-dd") ?? "無").SetFont(font).SetFontSize(10)));
				table.AddCell(new iText.Layout.Element.Cell().Add(new Paragraph(row.Qty.ToString()).SetFont(font).SetFontSize(10)));
			}


			doc.Add(table);
			doc.Close();

			return File(ms.ToArray(), "application/pdf", "StockBatch.pdf");
		}

		private async Task<IActionResult> ExportHistoryPdf(string searchValue, string startDate, string endDate, string expireFilter)
		{
			var query = from h in _context.SupStockHistories
						join sb in _context.SupStockBatches on h.StockBatchId equals sb.StockBatchId
						join sku in _context.ProdProductSkus on sb.SkuId equals sku.SkuId
						join p in _context.ProdProducts on sku.ProductId equals p.ProductId
						join b in _context.SupBrands on p.BrandId equals b.BrandId
						select new
						{
							h.StockHistoryId,
							sku.SkuCode,
							sb.BatchNumber,
							b.BrandName,
							p.ProductName,
							sb.ExpireDate,
							h.ChangeQty,
							h.ChangeType,
							h.RevisedDate,
							h.Remark
						};

			var today = DateTime.Today;

			// 過期與否
			if (!string.IsNullOrEmpty(expireFilter))
			{
				switch (expireFilter)
				{
					case "valid":
						query = query.Where(x => !x.ExpireDate.HasValue || x.ExpireDate.Value.Date >= today);
						break;
					case "expired":
						query = query.Where(x => x.ExpireDate.HasValue && x.ExpireDate.Value.Date < today);
						break;
				}
			}

			// 異動日期篩選
			if (DateTime.TryParse(startDate, out var sDate))
				query = query.Where(x => x.RevisedDate >= sDate);

			if (DateTime.TryParse(endDate, out var eDate))
			{
				var endOfDay = eDate.AddDays(1);
				query = query.Where(x => x.RevisedDate < endOfDay);
			}

			// 全局搜尋
			if (!string.IsNullOrEmpty(searchValue))
			{
				query = query.Where(x =>
					EF.Functions.Like(x.SkuCode, $"%{searchValue}%") ||
					EF.Functions.Like(x.BatchNumber, $"%{searchValue}%") ||
					EF.Functions.Like(x.ProductName, $"%{searchValue}%") ||
					EF.Functions.Like(x.BrandName, $"%{searchValue}%") ||
					EF.Functions.Like(x.Remark, $"%{searchValue}%")
				);
			}

			var data = await query.OrderBy(x => x.StockHistoryId).Take(MaxExportRows).ToListAsync();

			if (!data.Any())
				return Content("沒有資料可匯出");

			using var ms = new MemoryStream();
			var writer = new PdfWriter(ms);
			var pdf = new PdfDocument(writer);
			var doc = new Document(pdf, iText.Kernel.Geom.PageSize.A4.Rotate());
			var font = GetChineseFont();

			var columns = new[]
			{
				new { Title = "SkuCode", Func = (Func<dynamic, string>)(x => x.SkuCode) },
				new { Title = "批號", Func = (Func<dynamic, string>)(x => x.BatchNumber) },
				new { Title = "品牌名", Func = (Func<dynamic, string>)(x => x.BrandName) },
				new { Title = "商品名稱", Func = (Func<dynamic, string>)(x => x.ProductName) },
				new { Title = "到期日", Func = (Func<dynamic, string>)(x => x.ExpireDate.HasValue ? x.ExpireDate.Value.ToString("yyyy-MM-dd") : "無") },
				new { Title = "異動數量", Func = (Func<dynamic, string>)(x => x.ChangeQty.ToString()) },
				new { Title = "異動類型", Func = (Func<dynamic, string>)(x => x.ChangeType) },
				new { Title = "異動時間", Func = (Func<dynamic, string>)(x => x.RevisedDate.ToString("yyyy-MM-dd HH:mm")) },
				new { Title = "備註", Func = (Func<dynamic, string>)(x => x.Remark ?? "") } // ← 新增
			};

			var table = new iText.Layout.Element.Table(columns.Length).UseAllAvailableWidth();

			// 表頭置中
			foreach (var col in columns)
			{
				table.AddHeaderCell(new iText.Layout.Element.Cell()
					.Add(new Paragraph(col.Title).SetFont(font).SetFontSize(10))
					.SetTextAlignment(iText.Layout.Properties.TextAlignment.CENTER));
			}

			// 資料列
			foreach (var row in data)
			{
				table.AddCell(new iText.Layout.Element.Cell().Add(new Paragraph(row.SkuCode ?? "").SetFont(font).SetFontSize(10)));
				table.AddCell(new iText.Layout.Element.Cell().Add(new Paragraph(row.BatchNumber ?? "").SetFont(font).SetFontSize(10)));
				table.AddCell(new iText.Layout.Element.Cell().Add(new Paragraph(row.BrandName ?? "").SetFont(font).SetFontSize(10)));
				table.AddCell(new iText.Layout.Element.Cell().Add(new Paragraph(row.ProductName ?? "").SetFont(font).SetFontSize(10)));
				table.AddCell(new iText.Layout.Element.Cell().Add(new Paragraph(row.ExpireDate?.ToString("yyyy-MM-dd") ?? "無").SetFont(font).SetFontSize(10)));
				table.AddCell(new iText.Layout.Element.Cell().Add(new Paragraph(row.ChangeQty.ToString()).SetFont(font).SetFontSize(10)));
				table.AddCell(new iText.Layout.Element.Cell().Add(new Paragraph(row.ChangeType ?? "").SetFont(font).SetFontSize(10)));
				table.AddCell(new iText.Layout.Element.Cell().Add(new Paragraph(row.RevisedDate.ToString("yyyy-MM-dd HH:mm")).SetFont(font).SetFontSize(10)));
				table.AddCell(new iText.Layout.Element.Cell().Add(new Paragraph(row.Remark ?? "").SetFont(font).SetFontSize(10)));
			}

			doc.Add(table);
			doc.Close();

			return File(ms.ToArray(), "application/pdf", "StockHistory.pdf");
		}

		#endregion

		#region 初始化所有 SKU 批號
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> InitializeBatches()
		{
			try
			{
				var currentUserId = await GetCurrentUserNumberIdAsync();
				if (currentUserId == null)
					return Json(new { success = false, message = "找不到使用者資料" });

				var created = await InitializeStockBatchesAsync(currentUserId.Value);
				return Json(new { success = true, message = $"已初始化 {created} 個 SKU 的批號" });
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "初始化批號失敗");
				return Json(new { success = false, message = "初始化失敗，請稍後再試" });
			}
		}

		// 為「有 SKU 庫存但沒有任何正數批號」的啟用 SKU 補一個批號；整段一個交易，流水號加鎖取號
		private async Task<int> InitializeStockBatchesAsync(int creatorId)
		{
			await using var tx = await _context.Database.BeginTransactionAsync();
			await _context.Database.ExecuteSqlRawAsync(
				"EXEC sp_getapplock @Resource = 'SUP_StockBatchNumber', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000");

			var skuList = await _context.ProdProductSkus
				.Where(s => s.IsActive && s.StockQty > 0 && !s.SupStockBatches.Any(b => b.Qty > 0))
				.Select(s => new { s.SkuId, s.StockQty, BrandCode = s.Product.Brand.BrandCode })
				.ToListAsync();

			var today = DateTime.Today;
			var todayBatchNumbers = await _context.SupStockBatches
				.Where(sb => sb.CreatedDate >= today && sb.CreatedDate < today.AddDays(1))
				.Select(sb => sb.BatchNumber)
				.ToListAsync();

			int maxSeq = 0;
			foreach (var bn in todayBatchNumbers)
			{
				var seqStr = bn.Split('-').Last();
				if (int.TryParse(seqStr, out int seqNum))
					maxSeq = Math.Max(maxSeq, seqNum);
			}
			int nextSeq = maxSeq + 1;

			foreach (var sku in skuList)
			{
				_context.SupStockBatches.Add(new SupStockBatch
				{
					SkuId = sku.SkuId,
					Qty = sku.StockQty,
					BatchNumber = GenerateBatchNumber(sku.BrandCode, today, ref nextSeq),
					ManufactureDate = today,
					Creator = creatorId,
					CreatedDate = DateTime.Now
				});
			}

			await _context.SaveChangesAsync();
			await tx.CommitAsync();
			return skuList.Count;
		}

		private static string GenerateBatchNumber(string brandCode, DateTime today, ref int nextSeq)
		{
			if (string.IsNullOrEmpty(brandCode))
				brandCode = "XX";

			var datePart = today.ToString("yyyyMMdd");

			string batchNumber = $"{brandCode}{datePart}-{nextSeq:000}";
			nextSeq++;

			return batchNumber;
		}
		#endregion

		/// <summary>
		/// 到期報廢 (Expire)，自動 FIFO 扣庫
		/// 前端只需要傳 SkuId 與 ChangeQty，可選 Remark
		/// 回傳結果包含每個批次的扣庫紀錄 (batchMovements) 以及總扣庫數量 (expiredQty)
		/// 銷售出庫與退貨入庫由訂單流程帶真實訂單明細呼叫庫存服務，後台不提供手動入口
		/// </summary>
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ExpireStock([FromForm] StockBatchContactViewModel vm)
		{
			try
			{
				int expireQty = vm.ChangeQty ?? 0;
				if (expireQty <= 0)
					return Json(new { success = false, message = "異動數量必須大於 0" });

				var currentUserId = await GetCurrentUserNumberIdAsync();
				if (currentUserId == null)
					return Json(new { success = false, message = "找不到使用者資料" });

				var result = await _stockService.AdjustStockAsync(
					batchId: 0,
					skuId: vm.SkuId,
					changeQty: expireQty,
					isAdd: false,
					movementType: "Expire",
					reviserId: currentUserId.Value,
					remark: vm.Remark ?? string.Empty
				);

				if (!result.Success)
					return Json(new { success = false, message = result.Message });

				return Json(new
				{
					success = true,
					batchMovements = result.BatchMovements,
					expiredQty = result.AdjustedQty,
					totalStockQty = result.TotalStock
				});
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "到期報廢失敗 SkuId={SkuId}", vm?.SkuId);
				return Json(new { success = false, message = "報廢失敗，請稍後再試" });
			}
		}

	}
}
