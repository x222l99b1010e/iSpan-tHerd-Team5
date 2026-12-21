using tHerdBackend.Core.Interfaces.SUP;
using Microsoft.Extensions.Logging;
using tHerdBackend.Infra.Models;
using tHerdBackend.ORD.Rcl.Areas.ORD.ViewModels;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace tHerdBackend.ORD.Rcl.Areas.ORD.Controllers
{
    /// <summary>
    /// 後台購物車模擬測試：只在開發環境開放。
    /// 會在正式資料表建立訂單，正式環境一律回 404，避免測試訂單混進訂單管理。
    /// </summary>
    [Area("ORD")]
    [Route("ORD/[controller]/[action]")]
    public class CartTestController : Controller
    {
        private readonly tHerdDBContext _context;
        private readonly IStockService _stockService;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<CartTestController> _logger;

        public CartTestController(
            tHerdDBContext context,
            IStockService stockService,
            IWebHostEnvironment env,
            ILogger<CartTestController> logger)
        {
            _context = context;
            _stockService = stockService;
            _env = env;
            _logger = logger;
        }

        public override void OnActionExecuting(ActionExecutingContext context)
        {
            if (!_env.IsDevelopment())
            {
                context.Result = NotFound();
                return;
            }
            base.OnActionExecuting(context);
        }

        [HttpGet]
        public IActionResult Index() => View();

        // ======================================================
        // GET: ORD/CartTest/GetInitialCart
        // 模擬購物車資料
        // ======================================================
        [HttpGet]
        public IActionResult GetInitialCart()
        {
            var cartItems = new List<CartItemVM>
            {
                new CartItemVM
                {
                    ProductId = 14246,
                    SkuId = 2680,
                    ProductName = "Lake Avenue Nutrition, Omega-3 魚油，30 粒魚明膠軟膠囊（每粒軟膠囊 1,250 毫克）",
                    OptionName = "30 單位",
                    UnitPrice = 500.00m,
                    SalePrice = 346.00m,
                    Quantity = 1
                },
                new CartItemVM
                {
                    ProductId = 14246,
                    SkuId = 3388,
                    ProductName = "Lake Avenue Nutrition, Omega-3 魚油，30 粒魚明膠軟膠囊（每粒軟膠囊 1,250 毫克）",
                    OptionName = "90 單位",
                    UnitPrice = 1000.00m,
                    SalePrice = 898.00m,
                    Quantity = 1
                },
                new CartItemVM
                {
                    ProductId = 14600,
                    SkuId = 2869,
                    ProductName = "Optimum Nutrition, Opti-Women®，針對活躍 女性的多維生素，60 粒膠囊",
                    OptionName = "60 粒",
                    UnitPrice = 800.00m,
                    SalePrice = 656.00m,
                    Quantity = 1
                },
                new CartItemVM
                {
                    ProductId = 14600,
                    SkuId = 3387,
                    ProductName = "Optimum Nutrition, Opti-Women®，針對活躍 女性的多維生素，60 粒膠囊",
                    OptionName = "120 粒",
                    UnitPrice = 1300.00m,
                    SalePrice = 1188.00m,
                    Quantity = 1
                }
            };

            return Json(cartItems);
        }

        // ======================================================
        // POST: ORD/CartTest/Checkout
        // Step 1~5 全流程（含 SUP 出庫），全部在同一個交易裡，任何一步失敗整筆回滾
        // ======================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout([FromBody] CheckoutRequestVM request)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                // Step 1: 驗證購物車
                if (request?.CartItems == null || !request.CartItems.Any())
                    return Json(new CheckoutResponseVM { Success = false, Message = "購物車是空的" });
                if (request.CartItems.Any(i => i.Quantity <= 0))
                    return Json(new CheckoutResponseVM { Success = false, Message = "數量必須大於 0" });

                var errorList = new List<(string Product, string Option, string Status)>();
                decimal subtotal = 0;
                var prices = new Dictionary<int, decimal>();

                // Step 2: 檢查商品與庫存；單價以資料庫為準，不採用頁面送來的金額
                var skuIds = request.CartItems.Select(i => i.SkuId).Distinct().ToList();
                var skuById = await _context.ProdProductSkus
                    .AsNoTracking()
                    .Include(s => s.Product)
                    .Where(s => skuIds.Contains(s.SkuId))
                    .ToDictionaryAsync(s => s.SkuId);

                foreach (var item in request.CartItems)
                {
                    if (!skuById.TryGetValue(item.SkuId, out var sku) || sku.ProductId != item.ProductId)
                    {
                        errorList.Add(("未知商品", "無資料", "商品不存在"));
                        continue;
                    }

                    string optionNames = sku.SkuCode ?? "預設規格";
                    string status = "";

                    if (!sku.IsActive)
                        status = "已下架";

                    if (sku.StockQty <= 0 || sku.StockQty < item.Quantity)
                    {
                        if (!string.IsNullOrEmpty(status)) status += "、";
                        status += $"庫存不足 (庫存:{sku.StockQty}, 需求:{item.Quantity})";
                    }

                    var price = sku.SalePrice > 0 ? sku.SalePrice : sku.UnitPrice;
                    if (price == null)
                    {
                        if (!string.IsNullOrEmpty(status)) status += "、";
                        status += "沒有售價";
                    }

                    if (!string.IsNullOrEmpty(status))
                    {
                        errorList.Add((sku.Product?.ProductName ?? "未知商品", optionNames, status));
                        continue;
                    }

                    prices[item.SkuId] = price!.Value;
                    subtotal += price.Value * item.Quantity;
                }

                if (errorList.Any())
                {
                    await transaction.RollbackAsync();
                    var formattedErrors = string.Join("|||", errorList.Select(e => $"{e.Product}||{e.Option}||{e.Status}"));
                    return Json(new CheckoutResponseVM { Success = false, Message = "以下商品庫存不足或無法結帳：" + formattedErrors });
                }

                // Step 3: 建立訂單主檔（測試訂單一律未付款）
                string orderNo = await GenerateOrderNoAsync();
                var order = new OrdOrder
                {
                    OrderNo = orderNo,
                    UserNumberId = 1056,
                    OrderStatusId = "pending",
                    PaymentStatus = "pending",
                    ShippingStatusId = "unshipped",
                    Subtotal = subtotal,
                    DiscountTotal = 0,
                    ShippingFee = 0,
                    PaymentConfigId = 1000,
                    ReceiverName = "測試收件人",
                    ReceiverPhone = "0900000000",
                    ReceiverAddress = "測試地址",
                    HasShippingLabel = false,
                    IsVisibleToMember = true,
                    CreatedDate = DateTime.Now
                };

                _context.OrdOrders.Add(order);
                await _context.SaveChangesAsync();

                // Step 4: 建立訂單明細
                var orderItems = request.CartItems.Select(i => new OrdOrderItem
                {
                    OrderId = order.OrderId,
                    ProductId = i.ProductId,
                    SkuId = i.SkuId,
                    UnitPrice = prices[i.SkuId],
                    Qty = i.Quantity
                }).ToList();

                _context.OrdOrderItems.AddRange(orderItems);
                await _context.SaveChangesAsync();

                // Step 5: SUP 出庫。直接呼叫庫存服務（同一個 DbContext、同一個交易），
                // 不用 HTTP 呼叫自己的 API：那樣扣庫存不在這個交易裡，後面失敗回滾時前面已扣的庫存回不來。
                var reviserId = await GetCurrentUserNumberIdAsync();
                foreach (var item in orderItems)
                {
                    var result = await _stockService.AdjustStockAsync(
                        batchId: 0,
                        skuId: item.SkuId,
                        changeQty: item.Qty,
                        isAdd: false,
                        movementType: "Sale",
                        reviserId: reviserId,
                        remark: $"訂單編號：{orderNo}",
                        orderItemId: item.OrderItemId);

                    // 批次庫存不夠時服務不會回失敗，只會留下 RemainingQty，要一併檢查
                    if (!result.Success || result.RemainingQty > 0)
                    {
                        await transaction.RollbackAsync();
                        var reason = result.RemainingQty > 0 ? $"批次庫存不足，還差 {result.RemainingQty}" : result.Message;
                        return Json(new CheckoutResponseVM { Success = false, Message = $"庫存扣減失敗：SKU {item.SkuId} {reason}" });
                    }
                }

                // Step 6: 完成交易
                await transaction.CommitAsync();
                return Json(new CheckoutResponseVM
                {
                    Success = true,
                    Message = "訂單建立成功",
                    OrderNo = orderNo,
                    TotalAmount = subtotal
                });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "測試結帳失敗");
                return Json(new CheckoutResponseVM { Success = false, Message = "結帳失敗，詳細原因請看伺服器紀錄" });
            }
        }

        // 目前登入者的會員編號（寫進庫存異動紀錄的異動人員）
        private async Task<int> GetCurrentUserNumberIdAsync()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var number = await _context.AspNetUsers
                .Where(u => u.Id == userId)
                .Select(u => (int?)u.UserNumberId)
                .FirstOrDefaultAsync();
            return number ?? 0;
        }

        // ======================================================
        // 產生訂單編號 (yyyyMMdd + 7位流水號)
        // ======================================================
        private async Task<string> GenerateOrderNoAsync()
        {
            string prefix = DateTime.Now.ToString("yyyyMMdd");
            var last = await _context.OrdOrders
                .Where(o => o.OrderNo.StartsWith(prefix))
                .OrderByDescending(o => o.OrderNo)
                .FirstOrDefaultAsync();

            int next = 1;
            if (last != null && int.TryParse(last.OrderNo.Substring(8), out int lastNum))
                next = lastNum + 1;

            return $"{prefix}{next:D7}";
        }
    }
}
