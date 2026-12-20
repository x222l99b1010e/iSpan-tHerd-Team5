using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Infra.Models;
using tHerdBackend.ORD.Rcl.Areas.ORD.ViewModels;


namespace tHerdBackend.ORD.Rcl.Areas.ORD.Controllers
{
    [Area("ORD")]
    public class RmaController : Controller
    {
        private readonly tHerdDBContext _db;
        public RmaController(tHerdDBContext db) => _db = db;

        private static readonly string[] TabStatuses = { "pending", "review", "refunding", "reshipping", "done", "rejected" };
        private const int MaxReviewCommentLength = 500;

        // 狀態中文轉換
        private string GetStatusText(string? status) => (status ?? "").ToLowerInvariant() switch
        {
            "pending" => "待審核",
            "review" => "審核中",
            "refunding" => "退款中",
            "reshipping" => "補寄中",
            "done" => "處理完成",
            "rejected" => "駁回",
            _ => status ?? ""
        };

        // 退貨列表
        [HttpGet]
        public IActionResult Index(string? group = "all", int page = 1, int pageSize = 10, string? keyword = "")
        {
            var q = _db.OrdReturnRequests
                .AsNoTracking()
                .AsQueryable();

            // 搜尋：RMA（RmaId）或訂單號
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                q = q.Where(r => r.RmaId.Contains(keyword) || r.Order.OrderNo.Contains(keyword));
            }

            // 只接受已知的狀態頁籤，其他一律當全部
            if (group != null && TabStatuses.Contains(group))
                q = q.Where(r => r.Status == group);
            else
                group = "all";

            // 頁碼與每頁筆數夾在合法範圍，超過最後一頁就停在最後一頁
            pageSize = Math.Clamp(pageSize, 10, 100);
            var total = q.Count();
            var lastPage = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
            page = Math.Clamp(page, 1, lastPage);

            var list = q.OrderByDescending(r => r.CreatedDate)
                .ThenByDescending(r => r.ReturnRequestId)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(r => new ReturnListVM
                {
                    ReturnRequestId = r.ReturnRequestId,
                    OrderNo = r.Order.OrderNo,
                    TypeName = r.RequestType,
                    ScopeName = r.RefundScope,
                    StatusName = r.Status,
                    CreatedDate = r.CreatedDate
                })
                .ToList();

            // 各狀態頁籤的筆數一次分組算完
            var counts = _db.OrdReturnRequests.AsNoTracking()
                .GroupBy(x => x.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToList();
            var byStatus = counts
                .GroupBy(x => (x.Status ?? "").ToLowerInvariant())
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Count));
            var tabs = new Dictionary<string, int> { ["all"] = counts.Sum(x => x.Count) };
            foreach (var status in TabStatuses)
                tabs[status] = byStatus.GetValueOrDefault(status);

            var vm = new ReturnListPageVM
            {
                Keyword = keyword,
                Group = group,
                Tabs = tabs,
                Page = page,
                PageSize = pageSize,
                Total = total,
                Pages = (int)Math.Ceiling(total / (double)pageSize),
                RmaList = list
            };

            return View(vm);
        }

        // 明細（給 Modal）
        [HttpGet]
        public IActionResult GetReturnDetail(int id)
        {
            var r = _db.OrdReturnRequests
                .Include(x => x.Order)
                .Include(x => x.OrdReturnItems).ThenInclude(ri => ri.OrderItem)
                .AsNoTracking()
                .FirstOrDefault(x => x.ReturnRequestId == id);

            if (r == null) return Json(new { ok = false, message = "RMA not found." });

            var orderItemRows = _db.OrdOrderItems
                .AsNoTracking()
                .Where(oi => oi.OrderId == r.OrderId)
                .ToList();

            // 商品名稱與規格一次查回
            var productIds = orderItemRows.Select(x => x.ProductId).Distinct().ToList();
            var skuIds = orderItemRows.Select(x => x.SkuId).Distinct().ToList();
            var productNames = _db.ProdProducts.AsNoTracking()
                .Where(p => productIds.Contains(p.ProductId))
                .Select(p => new { p.ProductId, p.ProductName })
                .ToDictionary(p => p.ProductId, p => p.ProductName);
            var specs = _db.ProdProductSkus.AsNoTracking()
                .Where(s => skuIds.Contains(s.SkuId))
                .Select(s => new { s.SkuId, s.SpecCode })
                .ToDictionary(s => s.SkuId, s => s.SpecCode);
            string ProductNameOf(int productId) => productNames.GetValueOrDefault(productId) ?? $"商品 #{productId}";
            string SpecOf(int skuId) => specs.GetValueOrDefault(skuId) ?? $"SKU #{skuId}";

            var orderItems = orderItemRows
                .Select(oi => new
                {
                    productName = ProductNameOf(oi.ProductId),
                    skuSpec = SpecOf(oi.SkuId),
                    unitPrice = oi.UnitPrice,
                    qty = oi.Qty,
                    subTotal = oi.UnitPrice * oi.Qty
                })
                .ToList();

            var rmaItems = r.OrdReturnItems
                .OrderBy(i => i.RmaItemId)
                .Select(i => new
                {
                    productName = ProductNameOf(i.OrderItem.ProductId),
                    skuSpec = SpecOf(i.OrderItem.SkuId),
                    originalQty = i.OrderItem.Qty,
                    qty = i.Qty,
                    approvedQty = i.ApprovedQty,
                    refundQty = i.RefundQty,
                    reshipQty = i.ReshipQty,
                    refundUnitAmount = i.RefundUnitAmount
                })
                .ToList();

            var orderTotal = r.Order.Subtotal - r.Order.DiscountTotal + r.Order.ShippingFee;

            var dto = new
            {
                orderNo = r.Order.OrderNo,
                statusName = GetStatusText(r.Status), // 使用中文狀態
                originalStatus = r.Status, // 保留原始英文狀態供除錯
                reasonText = r.ReasonText,
                createdDate = r.CreatedDate.ToString("yyyy/MM/dd HH:mm"),
                orderSummary = new
                {
                    coupon = r.Order.CouponId.HasValue ? r.Order.CouponId.ToString() : "-",
                    discount = r.Order.DiscountTotal,
                    shippingFee = r.Order.ShippingFee,
                    total = orderTotal
                },
                orderItems = orderItems,
                rmaItems = rmaItems
            };

            return Json(new { ok = true, rma = dto });
        }

        // 狀態只能照流程走：待審核／審核中 → 退款中／補寄中 或 駁回；退款中／補寄中 → 結單。
        // 前端會依狀態隱藏按鈕，但後端也要擋，避免已結單的再被核准（重複退款）。
        private static bool IsStatus(string? status, params string[] allowed)
            => allowed.Contains((status ?? "").ToLowerInvariant());

        // 核准（退款/補寄）
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Approve(int id, string nextStatus)
        {
            if (nextStatus != "refunding" && nextStatus != "reshipping")
                return Json(new { ok = false, message = "核准狀態只能是退款或補寄。" });

            var r = _db.OrdReturnRequests.FirstOrDefault(x => x.ReturnRequestId == id);
            if (r == null) return Json(new { ok = false, message = "RMA not found." });
            if (!IsStatus(r.Status, "pending", "review"))
                return Json(new { ok = false, message = "只有待審核或審核中的申請可以核准。" });

            r.Status = nextStatus;
            r.RevisedDate = DateTime.Now;

            // 核准時核可數量 = 申請數量，再依退款或補寄填對應欄位
            var rmaItems = _db.OrdReturnItems.Where(x => x.ReturnRequestId == id).ToList();
            foreach (var item in rmaItems)
            {
                item.ApprovedQty = item.Qty;
                if (nextStatus == "refunding")
                    item.RefundQty = item.Qty;
                else
                    item.ReshipQty = item.Qty;
            }

            _db.SaveChanges();
            return Json(new { ok = true, message = "已更新狀態。" });
        }

        // 駁回
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Reject(int id, string? reason)
        {
            var r = _db.OrdReturnRequests.FirstOrDefault(x => x.ReturnRequestId == id);
            if (r == null) return Json(new { ok = false, message = "RMA not found." });
            if (!IsStatus(r.Status, "pending", "review"))
                return Json(new { ok = false, message = "只有待審核或審核中的申請可以駁回。" });

            reason = reason?.Trim();
            if (reason?.Length > MaxReviewCommentLength)
                return Json(new { ok = false, message = $"駁回原因最多 {MaxReviewCommentLength} 字。" });

            r.Status = "rejected";
            if (!string.IsNullOrEmpty(reason)) r.ReviewComment = reason;
            r.RevisedDate = DateTime.Now;
            _db.SaveChanges();
            return Json(new { ok = true, message = "已駁回。" });
        }

        // 結單
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Complete(int id)
        {
            var r = _db.OrdReturnRequests.FirstOrDefault(x => x.ReturnRequestId == id);
            if (r == null) return Json(new { ok = false, message = "RMA not found." });
            if (!IsStatus(r.Status, "refunding", "reshipping"))
                return Json(new { ok = false, message = "只有退款中或補寄中的申請可以結單。" });

            r.Status = "done";
            r.RevisedDate = DateTime.Now;
            _db.SaveChanges();
            return Json(new { ok = true, message = "已結單。" });
        }
    }
}