using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.ORD
{
	public class MemberOrderService : IMemberOrderService
	{
		private const int PageSize = 10;
		private const int ReasonMaxLength = 500;
		private const string NotFound = "找不到這張訂單";

		private readonly tHerdDBContext _db;
		private readonly int _unpaidCancelDays;

		public MemberOrderService(tHerdDBContext db, IOptions<OrderSettings> settings)
		{
			_db = db;
			_unpaidCancelDays = settings.Value.UnpaidCancelDays;
		}

		/// <summary>一張訂單，加上判斷能不能退換貨要的資料</summary>
		private sealed class OrderFacts
		{
			public OrdOrder Order { get; set; } = null!;
			public bool HasReturns { get; set; }
			public bool HasInProcess { get; set; }
			public int BoughtQty { get; set; }
			public int RefundedQty { get; set; }

			public string? WhyNoReturn(DateTime today)
				=> ReturnPolicy.WhyNot(new OrderState(Order.PaymentStatus, Order.ShippingStatusId, Order.OrderStatusId), Order.DeliveredDate, HasInProcess, BoughtQty - RefundedQty, today);
		}

		private IQueryable<OrdOrder> OrdersOf(int userNumberId)
			=> _db.OrdOrders.AsNoTracking().Where(o => o.UserNumberId == userNumberId && o.IsVisibleToMember);

		private static IQueryable<OrderFacts> Facts(IQueryable<OrdOrder> orders) => orders.Select(o => new OrderFacts
		{
			Order = o,
			HasReturns = o.OrdReturnRequests.Any(),
			HasInProcess = o.OrdReturnRequests.Any(r => ReturnStatuses.InProcess.Contains(r.Status)),
			BoughtQty = o.OrdOrderItems.Sum(i => i.Qty),
			RefundedQty = o.OrdReturnItems.Where(i => i.ReturnRequest.Status != ReturnStatuses.Rejected).Sum(i => i.RefundQty)
		});

		#region 訂單

		public async Task<PagedResult<MemberOrderRowDto>> GetOrdersAsync(int userNumberId, int page, CancellationToken ct = default)
		{
			var orders = OrdersOf(userNumberId);
			var total = await orders.CountAsync(ct);
			page = Paging.Clamp(page, total, PageSize);
			var rows = await Facts(orders.OrderByDescending(o => o.CreatedDate).ThenByDescending(o => o.OrderId)
				.Skip((page - 1) * PageSize).Take(PageSize)).ToListAsync(ct);
			var today = TaiwanTime.Today;
			return new PagedResult<MemberOrderRowDto>(rows.Select(r => Fill(new MemberOrderRowDto(), r, today)), total, page, PageSize);
		}

		public async Task<MemberOrderDto> GetOrderAsync(int userNumberId, int orderId, CancellationToken ct = default)
		{
			var facts = await FindAsync(userNumberId, orderId, ct);
			var order = facts.Order;
			var dto = Fill(new MemberOrderDto(), facts, TaiwanTime.Today);
			dto.ReceiverName = order.ReceiverName;
			dto.ReceiverPhone = order.ReceiverPhone;
			dto.ReceiverAddress = order.ReceiverAddress;
			dto.Subtotal = order.Subtotal;
			dto.DiscountTotal = order.DiscountTotal;
			dto.ShippingFee = order.ShippingFee;
			dto.LogisticsName = await _db.SupLogistics.Where(l => l.LogisticsId == order.LogisticsId).Select(l => l.LogisticsName).FirstOrDefaultAsync(ct);
			var specs = await SpecNamesOfAsync(orderId, ct);
			var items = await _db.OrdOrderItems.AsNoTracking().Where(i => i.OrderId == orderId).OrderBy(i => i.OrderItemId)
				.Select(i => new { i.OrderItemId, i.SkuId, i.Product.ProductName, i.UnitPrice, i.Qty })
				.ToListAsync(ct);
			dto.Items = items.ConvertAll(i => new MemberOrderItemDto
			{
				OrderItemId = i.OrderItemId,
				ProductName = i.ProductName,
				SpecName = specs[i.SkuId],
				UnitPrice = i.UnitPrice,
				Qty = i.Qty
			});
			return dto;
		}

		private Task<Dictionary<int, string>> SpecNamesOfAsync(int orderId, CancellationToken ct)
			=> _db.ProdProductSkus.Where(s => _db.OrdOrderItems.Any(i => i.OrderId == orderId && i.SkuId == s.SkuId)).SpecNamesAsync(ct);

		private async Task<OrderFacts> FindAsync(int userNumberId, int orderId, CancellationToken ct)
			=> await Facts(OrdersOf(userNumberId).Where(o => o.OrderId == orderId)).FirstOrDefaultAsync(ct)
				?? throw new UserFacingException(NotFound);

		private T Fill<T>(T dto, OrderFacts facts, DateTime today) where T : MemberOrderRowDto
		{
			var order = facts.Order;
			dto.OrderId = order.OrderId;
			dto.OrderNo = order.OrderNo;
			dto.PaymentStatus = order.PaymentStatus.ToLowerInvariant();
			dto.ShippingStatus = order.ShippingStatusId.ToLowerInvariant();
			dto.OrderStatus = order.OrderStatusId.ToLowerInvariant();
			dto.TotalAmount = order.Subtotal - order.DiscountTotal + order.ShippingFee;
			dto.CreatedDate = order.CreatedDate;
			dto.DeliveredDate = order.DeliveredDate;
			dto.TrackingNumber = order.TrackingNumber;
			dto.CanPay = OrderStatusRules.CanPay(order.PaymentStatus, order.OrderStatusId);
			dto.CanCancel = OrderStatusRules.CanMemberCancel(new OrderState(order.PaymentStatus, order.ShippingStatusId, order.OrderStatusId));
			if (dto.CanPay && _unpaidCancelDays > 0 && order.CreatedDate.AddDays(_unpaidCancelDays) is var deadline && deadline > TaiwanTime.Now) dto.PayBefore = deadline;
			dto.HasReturns = facts.HasReturns;
			dto.WhyNoReturn = facts.WhyNoReturn(today);
			if (order.DeliveredDate is { } delivered)
			{
				dto.ReturnLastDay = ReturnPolicy.LastDay(delivered);
				dto.ReturnDaysLeft = (dto.ReturnLastDay.Value - today).Days;
			}
			return dto;
		}

		#endregion

		#region 退換貨

		public async Task<PagedResult<MemberReturnDto>> GetReturnsAsync(int userNumberId, int? orderId, int page, CancellationToken ct = default)
		{
			var requests = _db.OrdReturnRequests.AsNoTracking().Where(r => r.Order.UserNumberId == userNumberId && r.Order.IsVisibleToMember);
			if (orderId != null) requests = requests.Where(r => r.OrderId == orderId);
			var total = await requests.CountAsync(ct);
			page = Paging.Clamp(page, total, PageSize);
			var rows = await requests.OrderByDescending(r => r.CreatedDate).ThenByDescending(r => r.ReturnRequestId)
				.Skip((page - 1) * PageSize).Take(PageSize)
				.Select(r => new
				{
					Row = r,
					r.Order.OrderNo,
					Items = r.OrdReturnItems.OrderBy(i => i.RmaItemId)
						.Select(i => new { i.OrderItem.Product.ProductName, i.OrderItem.SkuId, i.Qty, i.ApprovedQty }).ToList()
				})
				.ToListAsync(ct);

			var skuIds = rows.SelectMany(r => r.Items).Select(i => i.SkuId).Distinct().ToList();
			var specs = await _db.ProdProductSkus.Where(s => skuIds.Contains(s.SkuId)).SpecNamesAsync(ct);
			var codes = await OrderCodeBook.LoadAsync(_db, ct);
			return new PagedResult<MemberReturnDto>(rows.Select(r => new MemberReturnDto
			{
				ReturnRequestId = r.Row.ReturnRequestId,
				RmaId = r.Row.RmaId ?? r.Row.ReturnRequestId.ToString(),
				OrderNo = r.OrderNo,
				Type = r.Row.RequestType.ToLowerInvariant(),
				TypeText = codes.Text(ReturnCodes.TypeCodeId, r.Row.RequestType),
				IsWholeOrder = ReturnCodes.IsWholeOrder(r.Row.RefundScope),
				Status = r.Row.Status.ToLowerInvariant(),
				ReasonText = codes.ReturnReasonText(r.Row.ReasonCode, r.Row.ReasonText),
				ReviewComment = r.Row.ReviewComment,
				CreatedDate = r.Row.CreatedDate,
				Items = r.Items.ConvertAll(i => new MemberReturnItemDto
				{
					ProductName = i.ProductName,
					SpecName = specs[i.SkuId],
					Qty = i.Qty,
					ApprovedQty = r.Row.ReviewedDate == null ? null : i.ApprovedQty
				})
			}), total, page, PageSize);
		}

		public async Task<ReturnFormDto> GetReturnFormAsync(int userNumberId, int orderId, CancellationToken ct = default)
		{
			var facts = await FindAsync(userNumberId, orderId, ct);
			if (facts.WhyNoReturn(TaiwanTime.Today) is { } reason) throw new UserFacingException(reason);

			var specs = await SpecNamesOfAsync(orderId, ct);
			var items = await _db.OrdOrderItems.AsNoTracking().Where(i => i.OrderId == orderId).OrderBy(i => i.OrderItemId)
				.Select(i => new
				{
					i.OrderItemId,
					i.SkuId,
					i.Product.ProductName,
					i.Qty,
					ReturnedQty = i.OrdReturnItems.Where(r => r.ReturnRequest.Status != ReturnStatuses.Rejected).Sum(r => r.RefundQty)
				})
				.ToListAsync(ct);
			var codes = await OrderCodeBook.LoadAsync(_db, ct);
			return new ReturnFormDto
			{
				OrderId = orderId,
				OrderNo = facts.Order.OrderNo,
				LastDay = ReturnPolicy.LastDay(facts.Order.DeliveredDate!.Value),
				CanWholeOrder = facts.RefundedQty == 0,
				Types = codes.Options(ReturnCodes.TypeCodeId),
				Reasons = [.. codes.Options(ReturnCodes.ReasonCodeId).OrderBy(r => r.Value == ReturnCodes.OtherReason).Select(r => new ReturnReasonOption(r.Value, r.Text, r.Value == ReturnCodes.Unwanted))],
				Items = items.ConvertAll(i => new ReturnFormItemDto
				{
					OrderItemId = i.OrderItemId,
					ProductName = i.ProductName,
					SpecName = specs[i.SkuId],
					Qty = i.Qty,
					MaxQty = i.Qty - i.ReturnedQty
				})
			};
		}

		public Task<string> CreateReturnAsync(int userNumberId, ReturnCreateDto dto, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				// 同一張訂單同時送出好幾次時要排隊。先鎖申請再鎖訂單，和後台結案的順序一樣，兩邊同時進行才不會互等
				await _db.OrdReturnRequests.FromSql($"SELECT * FROM ORD_ReturnRequest WITH (UPDLOCK) WHERE OrderId = {dto.OrderId}").AsNoTracking().ToListAsync(ct);
				await _db.OrdOrders.FromSql($"SELECT * FROM ORD_Order WITH (UPDLOCK) WHERE OrderId = {dto.OrderId}").AsNoTracking().ToListAsync(ct);

				var form = await GetReturnFormAsync(userNumberId, dto.OrderId, ct);
				var type = Pick(form.Types, dto.Type) ?? throw new UserFacingException("請選擇退款或補寄");
				var reason = Pick(form.Reasons, dto.ReasonCode) ?? throw new UserFacingException("請選擇退換貨原因");
				if (type == ReturnCodes.Reship && reason == ReturnCodes.Unwanted) throw new UserFacingException("商品沒有問題時只能退款，不能補寄");
				var note = dto.ReasonText?.Trim();
				if (note?.Length > ReasonMaxLength) throw new UserFacingException($"原因說明最多 {ReasonMaxLength} 個字");

				var now = TaiwanTime.Now;
				var request = new OrdReturnRequest
				{
					RmaId = await OrderNumbers.NextReturnAsync(_db, ct),
					OrderId = dto.OrderId,
					RequestType = type,
					ReasonCode = reason,
					ReasonText = string.IsNullOrEmpty(note) ? null : note,
					Status = ReturnStatuses.Pending,
					Creator = userNumberId,
					CreatedDate = now
				};
				switch (dto.Scope)
				{
					// 整筆的申請不建明細，資料庫也會擋
					case ReturnCodes.ScopeOrder when form.CanWholeOrder:
						request.RefundScope = ReturnCodes.ScopeOrder;
						break;
					case ReturnCodes.ScopeOrder:
						throw new UserFacingException("這張訂單之前退過一部分商品，請改成選擇商品");
					case ReturnCodes.ScopeItems:
						request.RefundScope = ReturnCodes.ScopeItems;
						request.OrdReturnItems = CheckItems(form, dto.Items, now);
						break;
					default:
						throw new UserFacingException("請選擇要退換整筆訂單，還是部分商品");
				}

				_db.OrdReturnRequests.Add(request);
				await _db.SaveChangesAsync(ct);
				return request.RmaId;
			}, ct);

		private static string? Pick(IEnumerable<StatusOption> options, string? value) => options.FirstOrDefault(o => o.Value == value)?.Value;

		private static List<OrdReturnItem> CheckItems(ReturnFormDto form, List<ReturnCreateItemDto>? picked, DateTime now)
		{
			if (picked is not { Count: > 0 }) throw new UserFacingException("請選擇要退換的商品");
			if (picked.DistinctBy(i => i?.OrderItemId).Count() != picked.Count) throw new UserFacingException("同一項商品選了兩次，請重新選擇");
			return picked.ConvertAll(pick =>
			{
				var item = form.Items.Find(i => i.OrderItemId == pick?.OrderItemId)
					?? throw new UserFacingException("選的商品不在這張訂單裡，請關掉視窗重新打開");
				if (item.MaxQty == 0) throw new UserFacingException($"「{item.ProductName}」已經退過了");
				if (pick.Qty < 1 || pick.Qty > item.MaxQty) throw new UserFacingException($"「{item.ProductName}」的件數請填 1 到 {item.MaxQty}");
				return new OrdReturnItem { OrderId = form.OrderId, OrderItemId = item.OrderItemId, Qty = pick.Qty, CreatedDate = now };
			});
		}

		#endregion
	}
}
