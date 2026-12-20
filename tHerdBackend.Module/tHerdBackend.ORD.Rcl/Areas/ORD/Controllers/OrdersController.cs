using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;
using tHerdBackend.ORD.Rcl.Areas.ORD.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace tHerdBackend.ORD.Rcl.Areas.ORD.Controllers
{
	[Area("ORD")]
	public class OrdersController : Controller
	{
        // 批次更新、批次列印一次最多處理的訂單數（列表每頁最多 100 筆）
        private const int MaxBatchOrders = 100;

        private readonly tHerdDBContext _db;
        private readonly ILogger<OrdersController> _logger;

        public OrdersController(tHerdDBContext db, ILogger<OrdersController> logger)
        {
            _db = db;
            _logger = logger;
        }

        // GET: /ORD/Orders
        public async Task<IActionResult> Index(
			string? Keyword,
			string? OrderStatusId,
			string? PaymentStatus,
			string? ShippingStatusId,
			DateTime? StartDate = null,  
			DateTime? EndDate = null,
            string SortBy = "CreatedDate",
			string SortDirection = "DESC",
			int PageNumber = 1,
			int PageSize = 10)
		{
			var query = _db.OrdOrders.AsNoTracking().AsQueryable();

			if (!string.IsNullOrWhiteSpace(Keyword))
			{
				query = query.Where(o =>
					o.OrderNo.Contains(Keyword) ||
					o.ReceiverName.Contains(Keyword) ||
					o.ReceiverPhone.Contains(Keyword));
			}

			if (!string.IsNullOrEmpty(OrderStatusId))
				query = query.Where(o => o.OrderStatusId == OrderStatusId);

			if (!string.IsNullOrEmpty(PaymentStatus))
				query = query.Where(o => o.PaymentStatus == PaymentStatus);

			if (!string.IsNullOrEmpty(ShippingStatusId))
				query = query.Where(o => o.ShippingStatusId == ShippingStatusId);
			// 起訖日填反時自動對調；迄日含當天
			if (StartDate > EndDate)
				(StartDate, EndDate) = (EndDate, StartDate);

			if (StartDate.HasValue)
			{
				var from = StartDate.Value.Date;
				query = query.Where(o => o.CreatedDate >= from);
			}

			if (EndDate.HasValue && EndDate.Value.Date < DateTime.MaxValue.Date)
			{
				var to = EndDate.Value.Date.AddDays(1);
				query = query.Where(o => o.CreatedDate < to);
			}

            var ordered = (SortBy?.ToLower(), SortDirection?.ToUpper()) switch
			{
				("orderno", "ASC") => query.OrderBy(o => o.OrderNo),
				("orderno", _) => query.OrderByDescending(o => o.OrderNo),

				("paymentstatus", "ASC") => query.OrderBy(o => o.PaymentStatus),
				("paymentstatus", _) => query.OrderByDescending(o => o.PaymentStatus),

				("shippingstatusid", "ASC") => query.OrderBy(o => o.ShippingStatusId),
				("shippingstatusid", _) => query.OrderByDescending(o => o.ShippingStatusId),

				("totalamount", "ASC") => query.OrderBy(o => o.Subtotal - o.DiscountTotal + o.ShippingFee),
				("totalamount", _) => query.OrderByDescending(o => o.Subtotal - o.DiscountTotal + o.ShippingFee),

				("createddate", "ASC") => query.OrderBy(o => o.CreatedDate),
				_ => query.OrderByDescending(o => o.CreatedDate),
			};
			// 排序欄位相同時用訂單編號排，翻頁才不會重複或漏掉
			query = ordered.ThenByDescending(o => o.OrderId);

			// 分頁
			PageNumber = Math.Max(1, PageNumber);
			PageSize = Math.Clamp(PageSize, 5, 100);
			var totalItems = await query.CountAsync();

			var orderEntities = await query
				.Skip((PageNumber - 1) * PageSize)
				.Take(PageSize)
				.ToListAsync();

			// 會員姓名一次查回本頁的人，不逐筆查
			var userNumbers = orderEntities.Select(o => o.UserNumberId).Distinct().ToList();
			var userNames = (await _db.AspNetUsers
				.Where(m => userNumbers.Contains(m.UserNumberId))
				.Select(m => new { m.UserNumberId, Name = m.LastName + m.FirstName })
				.ToListAsync())
				.GroupBy(m => m.UserNumberId)
				.ToDictionary(g => g.Key, g => g.First().Name);

			List<string> codeIds = new() { "04", "05", "07" };
			var sysStatuses = await GetsysStatuses("ORD", codeIds);

			var sysPaymentStatus = StatusDictionary("04", sysStatuses);
			var sysShippingStatus = StatusDictionary("05", sysStatuses);
			var sysOrderStatus = StatusDictionary("07", sysStatuses);

			// 包裝 VM
			var orders = orderEntities.Select(o => new OrderListItemVM
			{
				OrderId = o.OrderId,
				OrderNo = o.OrderNo,
				UserNumberId = o.UserNumberId,
				UserName = userNames.GetValueOrDefault(o.UserNumberId),
                PaymentStatus = o.PaymentStatus,
				PaymentStatusName = GetSysCodeDesc(o.PaymentStatus, sysPaymentStatus),
				OrderStatusId = o.OrderStatusId,
				OrderStatusName = GetSysCodeDesc(o.OrderStatusId, sysOrderStatus),
				ShippingStatusId = o.ShippingStatusId,
				ShippingStatusName = GetSysCodeDesc(o.ShippingStatusId, sysShippingStatus),
				Subtotal = o.Subtotal,
				DiscountTotal = o.DiscountTotal,
				ShippingFee = o.ShippingFee,
				CreatedDate = o.CreatedDate,
				RevisedDate = o.RevisedDate,
				ReceiverName = o.ReceiverName,
				ReceiverPhone = o.ReceiverPhone,

                IsVisibleToMember = o.IsVisibleToMember
            }).ToList();

			var pageVm = new PaginationVM
			{
				TotalCount = totalItems,
				CurrentPage = PageNumber,
				PageSize = PageSize,
				TotalPages = (int)Math.Ceiling((double)totalItems / PageSize)
			};

			var searchParams = new OrderSearchVM
			{
				Keyword = Keyword,
				OrderStatusId = OrderStatusId,
				PaymentStatus = PaymentStatus,
				ShippingStatusId = ShippingStatusId,
				SortBy = SortBy,
				SortDirection = SortDirection,
				PageNumber = PageNumber,
				PageSize = PageSize,


                StartDate = StartDate?.Date,
                EndDate = EndDate?.Date
            };

			var vm = new OrderListVM
			{
				Orders = orders,
				Pagination = pageVm,
				SearchParams = searchParams,
				PaymentStatusOptions = sysPaymentStatus,
				ShippingStatusOptions = sysShippingStatus,
				OrderStatusOptions = sysOrderStatus
			};

			return View(vm);
		}

        // 即點即查訂單明細 (AJAX)
        [HttpGet]
        public async Task<IActionResult> GetOrderDetails(int orderId)
        {
            // 撈訂單主檔
            var order = await _db.OrdOrders
                .Where(o => o.OrderId == orderId)
                .Select(o => new
                {
                    orderId = o.OrderId,
                    receiverName = o.ReceiverName,
                    receiverPhone = o.ReceiverPhone,
                    receiverAddress = o.ReceiverAddress,
                    shippingStatusId = o.ShippingStatusId,  
                    trackingNumber = o.TrackingNumber,      
                    shippingMethod = _db.SupLogistics
                        .Where(l => l.LogisticsId == o.LogisticsId)
                        .Select(l => l.ShippingMethod)
                        .FirstOrDefault(),
                    couponName = _db.MktCoupons
                        .Where(c => c.CouponId == o.CouponId)
                        .Select(c => c.CouponName) 
                        .FirstOrDefault(),
                    discountTotal = o.DiscountTotal,
                    shippingFee = o.ShippingFee,
                    totalAmount = o.Subtotal - o.DiscountTotal + o.ShippingFee
                })
                .FirstOrDefaultAsync();

            if (order == null)
                return Json(new { error = "找不到訂單" });

            // 撈訂單明細
            var items = await (
                from i in _db.OrdOrderItems
                join p in _db.ProdProducts on i.ProductId equals p.ProductId
                join s in _db.ProdProductSkus on i.SkuId equals s.SkuId
                where i.OrderId == orderId
                select new
                {
                    productName = p.ProductName,
                    skuSpec = s.SpecCode,
                    unitPrice = i.UnitPrice,
                    qty = i.Qty,
                    stockQty = _db.SupStockBatches
                        .Where(st => st.SkuId == s.SkuId)
                        .Sum(st => st.Qty),
                    subtotal = i.UnitPrice * i.Qty
                }).ToListAsync();

            return Json(new { order, items });
        }


        private const string SHIPPING_SHIPPED_CODE = "shipped";
        // 出貨前的物流狀態；改回這些狀態時清掉出貨單號，配送中、已送達、退回則保留
        private static readonly string[] PRE_SHIPMENT_CODES = { "unshipped", "pending", "picking", "packed" };

        // 單筆與批次共用的出貨單號規則；有新產生單號時回傳 true
        private static bool ApplyTrackingNumber(OrdOrder order, string shippingStatusId)
        {
            if (string.Equals(shippingStatusId, SHIPPING_SHIPPED_CODE, StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrEmpty(order.TrackingNumber)) return false;
                order.TrackingNumber = GenerateTrackingNo(order.OrderId);
                return true;
            }
            if (PRE_SHIPMENT_CODES.Contains(shippingStatusId, StringComparer.OrdinalIgnoreCase))
                order.TrackingNumber = null;
            return false;
        }

        // 欄位對應的系統代碼類別；不在清單內的欄位不能改
        private static string? StatusCodeIdOf(string? field) => field switch
        {
            "PaymentStatus" => "04",
            "ShippingStatusId" => "05",
            "OrderStatusId" => "07",
            _ => null
        };

        private Task<bool> IsValidStatusAsync(string codeId, string? value) =>
            _db.SysCodes.AnyAsync(c => c.ModuleId == "ORD" && c.CodeId == codeId && c.CodeNo == value && c.IsActive);
        private static string GenerateTrackingNo(int orderId) =>
            $"TRK{TaiwanTime.Now:yyMMdd}{orderId:D6}";

        // 即點即改訂單狀態 (AJAX)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateOrderStatus(int orderId, string field, string value)
        {
            var codeId = StatusCodeIdOf(field);
            if (codeId == null) return Json(new { success = false, message = "不能修改這個欄位" });
            if (!await IsValidStatusAsync(codeId, value)) return Json(new { success = false, message = "狀態代碼不正確" });

            var order = await _db.OrdOrders.FirstOrDefaultAsync(o => o.OrderId == orderId);
            if (order == null) return Json(new { success = false, message = "找不到訂單" });

            var isShippedStatus = false;

            try
            {
                switch (field)
                {
                    case "PaymentStatus":
                        order.PaymentStatus = value;
                        break;

                    case "ShippingStatusId":
                        order.ShippingStatusId = value;
                        isShippedStatus = ApplyTrackingNumber(order, value);
                        break;

                    case "OrderStatusId":
                        order.OrderStatusId = value;
                        break;
                }

                order.RevisedDate = DateTime.Now;
                await _db.SaveChangesAsync();

                return Json(new
                {
                    success = true,
                    trackingNo = isShippedStatus ? order.TrackingNumber : null,
                    isShipped = isShippedStatus,
                    newStatus = value
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "更新訂單 {OrderId} 的 {Field} 失敗", orderId, field);
                return Json(new { success = false, message = "更新失敗，請稍後再試" });
            }
        }

        // 批量更新訂單狀態
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkUpdateOrders(
		[FromForm] List<int> orderIds,
		[FromForm] string? shippingStatusId,
		[FromForm] string? orderStatusId)
        {
            if (orderIds == null || !orderIds.Any())
                return Json(new { success = false, message = "沒有選擇訂單" });
            if (orderIds.Count > MaxBatchOrders)
                return Json(new { success = false, message = $"一次最多更新 {MaxBatchOrders} 筆訂單" });
            if (!string.IsNullOrEmpty(shippingStatusId) && !await IsValidStatusAsync("05", shippingStatusId))
                return Json(new { success = false, message = "物流狀態代碼不正確" });
            if (!string.IsNullOrEmpty(orderStatusId) && !await IsValidStatusAsync("07", orderStatusId))
                return Json(new { success = false, message = "訂單狀態代碼不正確" });

            try
            {
                var orders = await _db.OrdOrders
                                      .Where(o => orderIds.Contains(o.OrderId))
                                      .ToListAsync();

                if (!orders.Any())
                    return Json(new { success = false, message = "找不到訂單" });

                foreach (var order in orders)
                {
                    if (!string.IsNullOrEmpty(shippingStatusId))
                    {
                        order.ShippingStatusId = shippingStatusId;
                        ApplyTrackingNumber(order, shippingStatusId);
                    }

                    if (!string.IsNullOrEmpty(orderStatusId))
                        order.OrderStatusId = orderStatusId;

                    order.RevisedDate = DateTime.Now;
                }

                await _db.SaveChangesAsync();

                var generated = orders.Where(o => !string.IsNullOrEmpty(o.TrackingNumber))
                                      .Select(o => new { o.OrderId, o.TrackingNumber })
                                      .ToList();

                return Json(new { success = true, generated });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "批次更新訂單失敗，共 {Count} 筆", orderIds.Count);
                return Json(new { success = false, message = "批次更新失敗，請稍後再試" });
            }
        }

        // 批量列印出貨單；ids 是逗號分隔的訂單編號
        public async Task<IActionResult> PrintOrders(string ids)
		{
			if (string.IsNullOrEmpty(ids))
				return Content("沒有選擇訂單");

			var parts = ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
			if (parts.Length > MaxBatchOrders)
				return Content($"一次最多列印 {MaxBatchOrders} 筆訂單");

			var orderIds = new HashSet<int>();
			foreach (var part in parts)
			{
				if (!int.TryParse(part, out var id) || id <= 0)
					return Content("訂單編號格式不正確");
				orderIds.Add(id);
			}

			var orders = await _db.OrdOrders
				.Where(o => orderIds.Contains(o.OrderId))
				.Select(o => new PrintOrderVM
				{
					Order = o,
					ShippingMethod = _db.SupLogistics
						.Where(l => l.LogisticsId == o.LogisticsId)
						.Select(l => l.ShippingMethod)
						.FirstOrDefault(),
                    CouponName = _db.MktCoupons
                        .Where(c => c.CouponId == o.CouponId)
                        .Select(c => c.CouponName) 
                        .FirstOrDefault(),
                    Items = _db.OrdOrderItems
						.Where(i => i.OrderId == o.OrderId)
						.Join(_db.ProdProducts, i => i.ProductId, p => p.ProductId,
							(i, p) => new { i, p.ProductName })
						.Join(_db.ProdProductSkus, ip => ip.i.SkuId, s => s.SkuId,
							(ip, s) => new PrintOrderItemVM
							{
								ProductName = ip.ProductName,
								SpecCode = s.SpecCode,
								UnitPrice = ip.i.UnitPrice,
								Qty = ip.i.Qty,
                                Subtotal = ip.i.UnitPrice * ip.i.Qty
							})
						.ToList()
				})
				.ToListAsync();

			return View("PrintOrders", orders);
		}

        // 切換訂單對會員是否可見
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleVisible(int orderId, bool visible)
        {
            var order = await _db.OrdOrders.FirstOrDefaultAsync(o => o.OrderId == orderId);
            if (order == null)
                return Json(new { success = false, message = "找不到訂單" });

            order.IsVisibleToMember = visible;
            order.RevisedDate = DateTime.Now;
            await _db.SaveChangesAsync();

            return Json(new { success = true, visible });
        }



        // 讀取 sysCode 的描述
        private static string GetSysCodeDesc(string codeId, IEnumerable<SelectOption> sysStatuses)
		{
			var match = sysStatuses.FirstOrDefault(s => s.Value == codeId);
			return match != null ? match.Text : codeId;
		}

		private IEnumerable<SelectOption> StatusDictionary(string codeId, List<SysCode> sysStatuses)
		{
			return sysStatuses
				.Where(c => c.CodeId == codeId)
				.Select(x => new SelectOption
				{
					Value = x.CodeNo,
					Text = x.CodeDesc
				})
				.ToList();
		}

        // 撈系統代碼
        private async Task<List<SysCode>> GetsysStatuses(string ModuleId, List<string> codeIds)
		{
			return await _db.SysCodes
				.Where(c => c.ModuleId == ModuleId && codeIds.Contains(c.CodeId) && c.IsActive)
				.ToListAsync();
		}
    }
}
