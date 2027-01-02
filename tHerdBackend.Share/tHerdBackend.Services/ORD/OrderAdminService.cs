using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.DTOs.SUP.Stock;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.USER;

namespace tHerdBackend.Services.ORD
{
	public class OrderAdminService : IOrderAdminService
	{
		private const int MaxBatch = 100;
		// 綠界一直查不到結果時，最多比期限多等幾天
		private const int MaxExtraDays = 4;
		private const string NotFound = "找不到這張訂單，請重新整理";

		// 每筆付款要問一次綠界，會員不能等太久
		private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(10);
		private static readonly TimeSpan RecheckFor = TimeSpan.FromHours(3);

		private readonly tHerdDBContext _db;
		private readonly IStockService _stock;
		private readonly MemberRankService _ranks;
		private readonly IOrderPaymentService _payments;
		private readonly OrderSettings _settings;
		private readonly ILogger<OrderAdminService> _logger;
		private OrderCodeBook? _codes;

		public OrderAdminService(tHerdDBContext db, IStockService stock, MemberRankService ranks, IOrderPaymentService payments,
			IOptions<OrderSettings> settings, ILogger<OrderAdminService> logger)
		{
			_db = db;
			_stock = stock;
			_ranks = ranks;
			_payments = payments;
			_settings = settings.Value;
			_logger = logger;
		}

		private async Task<OrderCodeBook> CodesAsync(CancellationToken ct) => _codes ??= await OrderCodeBook.LoadAsync(_db, ct);

		#region 查詢

		public async Task<OrderStatusOptions> GetOptionsAsync(CancellationToken ct = default)
		{
			var codes = await CodesAsync(ct);
			return new OrderStatusOptions(codes.Options(OrderStatusField.Payment), codes.Options(OrderStatusField.Shipping), codes.Options(OrderStatusField.Order));
		}

		public async Task<(int Total, int Filtered, List<OrderRowDto> Rows)> GetListAsync(OrderFilter filter, ListQuery list, CancellationToken ct = default)
		{
			var all = _db.OrdOrders.AsNoTracking();
			var query = Filter(all, filter);

			var sorted = list.SortBy switch
			{
				"orderNo" => query.Sort(o => o.OrderNo, list.Descending),
				"total" => query.Sort(o => o.Subtotal - o.DiscountTotal + o.ShippingFee, list.Descending),
				"createdDate" => query.Sort(o => o.CreatedDate, list.Descending),
				_ => query.OrderByDescending(o => o.CreatedDate)
			};
			var rows = await sorted.ThenByDescending(o => o.OrderId)
				.Skip(list.Start).Take(list.Length)
				.Select(o => new
				{
					o.OrderId,
					o.OrderNo,
					MemberName = _db.AspNetUsers.Where(u => u.UserNumberId == o.UserNumberId).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
					State = new OrderState(o.PaymentStatus, o.ShippingStatusId, o.OrderStatusId),
					Total = o.Subtotal - o.DiscountTotal + o.ShippingFee,
					o.CreatedDate,
					o.IsVisibleToMember
				})
				.ToListAsync(ct);

			var codes = await CodesAsync(ct);
			StatusCell Cell(OrderState state, OrderStatusField field)
			{
				var options = codes.Options(field);
				var current = codes.Find(OrderCodeBook.CodeIdOf(field), state[field]);
				return new StatusCell(current?.Value ?? state[field], current?.Text ?? state[field],
					OrderStatusRules.Allowed(state, field, options.Select(o => o.Value)));
			}

			return (await all.CountAsync(ct), await query.CountAsync(ct), rows.Select(o => new OrderRowDto
			{
				OrderId = o.OrderId,
				OrderNo = o.OrderNo,
				MemberName = o.MemberName,
				Payment = Cell(o.State, OrderStatusField.Payment),
				Shipping = Cell(o.State, OrderStatusField.Shipping),
				Order = Cell(o.State, OrderStatusField.Order),
				Total = o.Total,
				CreatedDate = o.CreatedDate,
				IsVisibleToMember = o.IsVisibleToMember
			}).ToList());
		}

		private static IQueryable<OrdOrder> Filter(IQueryable<OrdOrder> query, OrderFilter filter)
		{
			var keyword = filter.Keyword?.Trim();
			if (!string.IsNullOrEmpty(keyword))
				query = query.Where(o => o.OrderNo.Contains(keyword) || o.ReceiverName.Contains(keyword) || o.ReceiverPhone.Contains(keyword));
			if (!string.IsNullOrEmpty(filter.Payment)) query = query.Where(o => o.PaymentStatus == filter.Payment);
			if (!string.IsNullOrEmpty(filter.Shipping)) query = query.Where(o => o.ShippingStatusId == filter.Shipping);
			if (!string.IsNullOrEmpty(filter.Order)) query = query.Where(o => o.OrderStatusId == filter.Order);

			var (from, to) = filter.From > filter.To ? (filter.To, filter.From) : (filter.From, filter.To);
			if (from is { } start) query = query.Where(o => o.CreatedDate >= start.Date);
			if (to?.DayAfter() is { } before) query = query.Where(o => o.CreatedDate < before);
			return query;
		}

		public async Task<List<OrderDetailsDto>> GetDetailsAsync(IReadOnlyCollection<int> orderIds, CancellationToken ct = default)
		{
			if (orderIds.Count > MaxBatch) throw new UserFacingException($"一次最多 {MaxBatch} 張訂單");

			var orders = await _db.OrdOrders.AsNoTracking().AsSplitQuery()
				.Where(o => orderIds.Contains(o.OrderId))
				.Select(o => new
				{
					Order = o,
					MemberName = _db.AspNetUsers.Where(u => u.UserNumberId == o.UserNumberId).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
					o.Logistics.ShippingMethod,
					// 前台結帳把用掉的優惠券記在訂單調整，沒有寫進訂單主檔
					CouponName = o.OrdOrderAdjustments.Where(a => a.CouponId != null).Select(a => a.Coupon.CouponName).FirstOrDefault() ?? o.Coupon.CouponName,
					Items = o.OrdOrderItems.OrderBy(i => i.OrderItemId).Select(i => new OrderItemRowDto
					{
						ProductName = i.Product.ProductName,
						SpecCode = i.Sku.SpecCode,
						UnitPrice = i.UnitPrice,
						Qty = i.Qty,
						StockQty = i.Sku.StockQty
					}).ToList(),
					Returns = o.OrdReturnRequests.OrderBy(r => r.ReturnRequestId).Select(r => new { r.ReturnRequestId, r.Status }).ToList(),
					PaymentChanges = o.OrdPaymentStatusHistories.OrderBy(h => h.PaymentHistoryId).Select(h => new
					{
						Row = h,
						CreatorName = _db.AspNetUsers.Where(u => u.UserNumberId == h.Creator).Select(u => u.LastName + u.FirstName).FirstOrDefault()
					}).ToList(),
					Receipts = o.OrdPayments.Where(p => p.Status == PaymentResults.Success && !p.SimulatePaid)
						.OrderBy(p => p.TradeDate ?? p.CreatedDate).ThenBy(p => p.PaymentId)
						.Select(p => new ReceiptRowDto(p.TradeDate ?? p.CreatedDate, p.Amount, p.TradeNo)).ToList()
				})
				.ToListAsync(ct);

			var codes = await CodesAsync(ct);
			var details = orders.ToDictionary(o => o.Order.OrderId, o =>
			{
				var state = StateOf(o.Order);
				return new OrderDetailsDto
				{
					OrderId = o.Order.OrderId,
					OrderNo = o.Order.OrderNo,
					MemberName = o.MemberName,
					PaymentText = codes.Text(OrderStatusField.Payment, state.Payment),
					ShippingText = codes.Text(OrderStatusField.Shipping, state.Shipping),
					OrderText = codes.Text(OrderStatusField.Order, state.Order),
					IsBeforeShipment = state.IsBeforeShipment,
					IsCancelled = state.IsCancelled,
					IsPaid = state.IsPaid,
					ReceiverName = o.Order.ReceiverName,
					ReceiverPhone = o.Order.ReceiverPhone,
					ReceiverAddress = o.Order.ReceiverAddress,
					ShippingMethod = o.ShippingMethod,
					TrackingNumber = o.Order.TrackingNumber,
					CreatedDate = o.Order.CreatedDate,
					DeliveredDate = o.Order.DeliveredDate,
					CompletedDate = o.Order.CompletedDate,
					Subtotal = o.Order.Subtotal,
					DiscountTotal = o.Order.DiscountTotal,
					ShippingFee = o.Order.ShippingFee,
					CouponName = o.CouponName,
					Items = o.Items,
					Returns = o.Returns.ConvertAll(r => new OrderReturnRefDto(r.ReturnRequestId, codes.Text(ReturnStatuses.CodeId, r.Status))),
					Receipts = o.Receipts,
					PaymentChanges = o.PaymentChanges.ConvertAll(h => new PaymentChangeRowDto(h.Row.CreatedDate, codes.Text(OrderStatusField.Payment, h.Row.FromStatus),
						codes.Text(OrderStatusField.Payment, h.Row.ToStatus), AuditInfoDto.Person(h.Row.Creator, h.CreatorName), h.Row.Reason))
				};
			});
			return orderIds.Distinct().Where(details.ContainsKey).Select(id => details[id]).ToList();
		}

		#endregion

		#region 修改狀態

		public async Task<string> ChangeStatusAsync(OrderStatusChangeDto change, int userId, CancellationToken ct = default)
		{
			var codes = await CodesAsync(ct);
			var name = NameOf(change.Field);
			var to = TargetOf(codes, change.Field, change.To);

			return await _db.InTransactionAsync(async () =>
			{
				if (AffectsRank(change.Field)) await _ranks.LockMembersAsync([change.OrderId], ct);
				var order = (await LockAsync([change.OrderId], ct)).FirstOrDefault() ?? throw new UserFacingException(NotFound);
				var state = StateOf(order);
				if (!OrderState.Is(state[change.Field], change.From))
					throw new UserFacingException($"訂單 {order.OrderNo} 的{name}剛被改成「{codes.Text(change.Field, state[change.Field])}」，請重新整理再處理");
				if (OrderStatusRules.WhyNot(state, change.Field, to.Value) is { } whyNot) throw new UserFacingException(whyNot);
				var reason = change.Reason;
				if (change.Field == OrderStatusField.Payment && to.Value == PaymentStatuses.Paid)
				{
					if (string.IsNullOrWhiteSpace(reason)) throw new UserFacingException($"手動改成「{to.Text}」請寫下原因");
					// 取消退款時款項早就收到了，不用再選
					if (!OrderState.Is(state.Payment, PaymentStatuses.Refunding)) reason = $"{Receive(order, change.ReceivedVia)}：{reason.Trim()}";
				}

				var notes = await ApplyAsync(order, state, change.Field, to.Value, reason, userId, ct);
				await _db.SaveChangesAsync(ct);
				if (AffectsRank(change.Field, state, order) && await _ranks.RefreshAsync(order.UserNumberId, ct) is { } rank) notes.Add(rank);
				if (to.Value is PaymentStatuses.Refunding or PaymentStatuses.Refunded or OrderStatuses.Cancelled
					&& await _db.OrdReturnRequests.AnyAsync(r => r.OrderId == order.OrderId && ReturnStatuses.InProcess.Contains(r.Status), ct))
					notes.Add("這張訂單有退換貨申請還沒結案，請到售後申請審核處理，不要重複退款或補寄");
				return string.Join('\n', notes.Prepend($"{name}已改成「{to.Text}」"));
			}, ct);
		}

		/// <summary>記下款項是怎麼收到的，回傳寫在原因前面的說明。用其他方式收款的寫一筆收款紀錄，之後又收到綠界的款項才看得出是多付的</summary>
		private string Receive(OrdOrder order, ReceivedVia? via)
		{
			if (via == ReceivedVia.MissedNotice) return "綠界漏接通知";
			if (via != ReceivedVia.Other) throw new UserFacingException("請選擇款項是怎麼收到的");

			var now = TaiwanTime.Now;
			_db.OrdPayments.Add(new OrdPayment
			{
				OrderId = order.OrderId,
				PaymentConfigId = order.PaymentConfigId,
				Amount = OrderPaymentService.AmountOf(order),
				Status = PaymentResults.Success,
				TradeDate = now,
				CreatedDate = now
			});
			return "其他方式收款";
		}

		public async Task<OrderBulkResultDto> ChangeStatusAsync(OrderBulkStatusDto change, int userId, CancellationToken ct = default)
		{
			// 付款狀態牽涉款項，一張一張確認
			if (change.Field == OrderStatusField.Payment) throw new UserFacingException("付款狀態不能批次修改");
			var ids = change.OrderIds.Distinct().ToList();
			if (ids.Count == 0) throw new UserFacingException("請先勾選訂單");
			if (ids.Count > MaxBatch) throw new UserFacingException($"一次最多修改 {MaxBatch} 張訂單");

			var codes = await CodesAsync(ct);
			var to = TargetOf(codes, change.Field, change.To);
			return await _db.InTransactionAsync(async () =>
			{
				var updated = 0;
				var trackingNumbers = new List<string>();
				var skipped = new List<string>();
				var rankMembers = new HashSet<int>();
				var cancelled = new List<(OrdOrder Order, OrderState State)>();
				if (AffectsRank(change.Field)) await _ranks.LockMembersAsync(ids, ct);
				var orders = await LockAsync(ids, ct);
				if (orders.Count < ids.Count) skipped.Add($"{ids.Count - orders.Count} 張訂單已經不存在");
				foreach (var order in orders)
				{
					var state = StateOf(order);
					if (OrderStatusRules.WhyNot(state, change.Field, to.Value) is { } reason)
					{
						skipped.Add($"{order.OrderNo}：{reason}");
						continue;
					}
					var before = order.TrackingNumber;
					await ApplyAsync(order, state, change.Field, to.Value, null, userId, ct, cancelled);
					updated++;
					if (AffectsRank(change.Field, state, order)) rankMembers.Add(order.UserNumberId);
					if (order.TrackingNumber != null && order.TrackingNumber != before) trackingNumbers.Add(order.TrackingNumber);
				}
				await ReleaseAsync(cancelled, userId, ct);
				await _db.SaveChangesAsync(ct);
				foreach (var member in rankMembers) await _ranks.RefreshAsync(member, ct);
				return new OrderBulkResultDto(updated, trackingNumbers, skipped);
			}, ct);
		}

		private static string NameOf(OrderStatusField field) => field switch
		{
			OrderStatusField.Payment => "付款狀態",
			OrderStatusField.Shipping => "配送狀態",
			_ => "訂單狀態"
		};

		private static StatusOption TargetOf(OrderCodeBook codes, OrderStatusField field, string to)
			=> codes.Find(OrderCodeBook.CodeIdOf(field), to) ?? throw new UserFacingException("沒有這個狀態，請重新整理再選一次");

		private static bool AffectsRank(OrderStatusField field) => field is OrderStatusField.Order or OrderStatusField.Payment;

		/// <summary>完成過的訂單才會影響會員等級：剛完成、改回未完成、退貨或退款</summary>
		private static bool AffectsRank(OrderStatusField field, OrderState before, OrdOrder order)
			=> AffectsRank(field) && (OrderState.Is(before.Order, OrderStatuses.Completed) || order.CompletedDate != null);

		private static OrderState StateOf(OrdOrder order) => new(order.PaymentStatus, order.ShippingStatusId, order.OrderStatusId);

		// 先鎖住再讀，兩個人同時改同一張訂單時，後面的會看到前面改完的狀態
		private Task<List<OrdOrder>> LockAsync(List<int> ids, CancellationToken ct)
			=> _db.OrdOrders
				.FromSqlRaw("SELECT * FROM ORD_Order WITH (UPDLOCK) WHERE OrderId IN (SELECT CAST([value] AS int) FROM OPENJSON({0}))", JsonSerializer.Serialize(ids))
				.OrderBy(o => o.OrderId)
				.ToListAsync(ct);

		/// <summary>寫入新狀態，連同跟著變的出貨單號、送達日、完成日、庫存與優惠券。回傳要告訴使用者的事</summary>
		/// <param name="cancelled">一次改很多張時傳入：取消的訂單先收集起來，最後由呼叫的人一次退券、加回庫存</param>
		private async Task<List<string>> ApplyAsync(OrdOrder order, OrderState state, OrderStatusField field, string to, string? reason, int userId, CancellationToken ct,
			List<(OrdOrder Order, OrderState State)>? cancelled = null)
		{
			var now = TaiwanTime.Now;
			var notes = new List<string>();
			_logger.LogInformation("訂單 {OrderNo} 的 {Field} 由 {From} 改成 {To}，修改人 {UserId}", order.OrderNo, field, state[field], to, userId);
			order.RevisedDate = now;
			switch (field)
			{
				case OrderStatusField.Payment:
					order.ChangePaymentStatus(to, userId, reason);
					break;

				case OrderStatusField.Shipping:
					order.ShippingStatusId = to;
					if (to == ShippingStatuses.Shipped && string.IsNullOrEmpty(order.TrackingNumber))
					{
						order.TrackingNumber = $"TRK{now:yyMMdd}{order.OrderId:D6}";
						notes.Add($"出貨單號：{order.TrackingNumber}");
					}
					else if (ShippingStatuses.BeforeShipment.Contains(to))
					{
						order.TrackingNumber = null;
					}
					// 會員從送達日起 7 天內可以申請退貨；改回配送中時清掉，退回時保留
					if (to == ShippingStatuses.Delivered) order.DeliveredDate = now;
					else if (to != ShippingStatuses.Returned) order.DeliveredDate = null;
					break;

				default:
					order.OrderStatusId = to;
					// 退換貨處理完改回已完成時保留原本的完成日，消費才會算在同一年
					if (to == OrderStatuses.Completed && !(OrderState.Is(state.Order, OrderStatuses.Returning) && order.CompletedDate != null)) order.CompletedDate = now;
					else if (to is OrderStatuses.Pending or OrderStatuses.Confirmed or OrderStatuses.Processing) order.CompletedDate = null;
					if (to != OrderStatuses.Cancelled) break;
					if (cancelled != null) cancelled.Add((order, state));
					else notes.AddRange((await ReleaseAsync([(order, state)], userId, ct))[order.OrderId]);
					break;
			}
			return notes;
		}

		/// <summary>
		/// 取消的訂單退還優惠券，還沒出貨的把商品加回庫存。已經退回的商品要先檢查能不能再賣，在退貨申請結案時加回，或由倉管自己入庫。
		/// 回傳每一張訂單要告訴使用者的事
		/// </summary>
		private async Task<Dictionary<int, List<string>>> ReleaseAsync(IReadOnlyList<(OrdOrder Order, OrderState State)> cancelled, int userId, CancellationToken ct)
		{
			var notes = cancelled.ToDictionary(c => c.Order.OrderId, _ => new List<string>());
			var unshipped = cancelled.Where(c => c.State.IsBeforeShipment).Select(c => c.Order).ToList();
			if (unshipped.Count > 0)
			{
				// 結帳是先用掉優惠券再扣庫存，這裡照同樣的順序，兩邊同時進行才不會互等
				var coupons = await ReturnCouponsAsync(unshipped, ct);
				await _db.SaveChangesAsync(ct);

				var ids = unshipped.ConvertAll(o => o.OrderId);
				var items = await _db.OrdOrderItems.Where(i => ids.Contains(i.OrderId))
					.Select(i => new { i.OrderId, i.OrderItemId, i.SkuId, i.Qty }).ToListAsync(ct);
				var orders = unshipped.ToDictionary(o => o.OrderId);
				// 所有訂單的商品一起加回，SKU 才會整批依編號上鎖
				if (items.Count > 0)
					await _stock.RestoreUnshippedAsync(items.ConvertAll(i => new OrderStockLine(i.OrderItemId, i.SkuId, i.Qty, CancelRemark(orders[i.OrderId], userId))), userId, null, ct);

				var restocked = items.GroupBy(i => i.OrderId).ToDictionary(g => g.Key, g => g.Sum(i => i.Qty));
				foreach (var order in unshipped)
				{
					if (restocked.TryGetValue(order.OrderId, out var qty) && userId != order.UserNumberId) notes[order.OrderId].Add($"已加回庫存：{qty} 件");
					if (coupons.TryGetValue(order.OrderId, out var coupon)) notes[order.OrderId].Add(coupon);
				}
			}
			foreach (var (order, state) in cancelled)
			{
				if (!state.IsBeforeShipment) notes[order.OrderId].Add("取消不會把退回的商品加回庫存。退貨申請結案時沒有加回的，檢查後請到庫存管理入庫");
				if (state.IsPaid) notes[order.OrderId].Add("這張訂單已經付款，請另外退款並修改付款狀態");
			}
			return notes;
		}

		private static string CancelRemark(OrdOrder order, int userId)
			=> (userId == AuditInfoDto.SystemUserId ? "超過期限沒有付款，自動取消訂單 " : userId == order.UserNumberId ? "會員取消訂單 " : "取消訂單 ") + order.OrderNo;

		/// <summary>退還這些訂單用掉的優惠券，期限不變。回傳有退券的訂單要告訴使用者的事</summary>
		private async Task<Dictionary<int, string>> ReturnCouponsAsync(IReadOnlyList<OrdOrder> orders, CancellationToken ct)
		{
			var result = new Dictionary<int, string>();
			var ids = orders.Select(o => o.OrderId).ToList();
			var applied = (await _db.OrdOrderAdjustments
					.Where(a => ids.Contains(a.OrderId) && a.CouponId != null).Select(a => new { a.OrderId, CouponId = a.CouponId!.Value }).ToListAsync(ct))
				.ToLookup(a => a.OrderId, a => a.CouponId);
			if (applied.Count == 0) return result;

			var members = orders.Where(o => applied.Contains(o.OrderId)).Select(o => o.UserNumberId).Distinct().ToList();
			var couponIds = applied.SelectMany(group => group).Distinct().ToList();
			var used = (await _db.UserCouponWallets.Include(w => w.Coupon)
					.Where(w => members.Contains(w.UserNumberId) && couponIds.Contains(w.CouponId) && w.Status == WalletCoupons.Used && w.UsedDate != null)
					.ToListAsync(ct))
				.ToLookup(w => (w.UserNumberId, w.CouponId));
			var now = TaiwanTime.Now;
			foreach (var order in orders)
			{
				// 錢包沒有記錄用在哪張訂單，取使用時間和下單時間最接近的那一張；同一批裡退過的不能再選
				var wallet = applied[order.OrderId].SelectMany(couponId => used[(order.UserNumberId, couponId)])
					.Where(w => w.Status == WalletCoupons.Used)
					.MinBy(w => (w.UsedDate!.Value - order.CreatedDate).Duration());
				if (wallet == null) continue;
				wallet.Status = WalletCoupons.Unused;
				wallet.UsedDate = null;
				result[order.OrderId] = wallet.Coupon.ExpireDate(wallet.ClaimedDate) < now ? "優惠券已退還，但是已經過期，不能再使用"
					: wallet.Coupon.IsStopped() ? "優惠券已退還，但是這張券已經停用，不能使用"
					: "優惠券已退還";
			}
			return result;
		}

		public async Task<string> CancelUnpaidAsync(int orderId, int userNumberId, CancellationToken ct = default)
		{
			var state = await _db.OrdOrders.Where(o => o.OrderId == orderId && o.UserNumberId == userNumberId && o.IsVisibleToMember)
				.Select(o => new OrderState(o.PaymentStatus, o.ShippingStatusId, o.OrderStatusId)).FirstOrDefaultAsync(ct)
				?? throw new UserFacingException(NotFound);
			if (state.IsCancelled) throw new UserFacingException("這張訂單已經取消了");
			if (!OrderStatusRules.CanMemberCancel(state)) throw new UserFacingException("只有還沒付款的訂單可以自己取消，其他情形請填客服表單");

			switch (await CheckMissedQuicklyAsync(orderId, ct))
			{
				case MissedPayment.Found:
					throw new UserFacingException("這張訂單已經收到款項，所以沒有取消。要取消的話，請填客服表單");
				case MissedPayment.Unknown:
					throw new UserFacingException("現在問不到付款結果，先不取消，請過幾分鐘再試。沒有付款的訂單過了期限也會自動取消");
			}

			return await _db.InTransactionAsync(async () =>
			{
				var order = (await LockAsync([orderId], ct)).FirstOrDefault();
				// 確認付款的時候可能剛好付款、被改狀態，或在另一個分頁取消了，鎖住再確認一次
				if (order == null || !await Unpaid().AnyAsync(o => o.OrderId == orderId, ct))
					throw new UserFacingException("這張訂單剛剛有變動，或已經有收款紀錄，沒有再取消。請重新整理看目前的狀態，有問題請填客服表單");
				var notes = await ApplyAsync(order, StateOf(order), OrderStatusField.Order, OrderStatuses.Cancelled, null, userNumberId, ct);
				await _db.SaveChangesAsync(ct);
				return string.Join('。', notes.Prepend("這張訂單不用再付款了"));
			}, ct);
		}

		/// <summary>向綠界確認有沒有付過款，太久沒有回答當成問不到</summary>
		private async Task<MissedPayment> CheckMissedQuicklyAsync(int orderId, CancellationToken ct)
		{
			using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
			limit.CancelAfter(CheckLimit);
			try
			{
				return await _payments.CheckMissedAsync(orderId, limit.Token);
			}
			catch (Exception ex) when (limit.IsCancellationRequested && !ct.IsCancellationRequested)
			{
				_logger.LogWarning(ex, "會員取消訂單 {OrderId} 時，綠界太久沒有回答", orderId);
				return MissedPayment.Unknown;
			}
		}

		public async Task<int> RecheckCancelledAsync(CancellationToken ct = default)
		{
			var since = TaiwanTime.Now - RecheckFor;
			var ids = await _db.OrdOrders.Where(o => o.OrderStatusId == OrderStatuses.Cancelled && o.RevisedDate > since
					&& (o.PaymentStatus == PaymentStatuses.Pending || o.PaymentStatus == PaymentStatuses.Failed))
				.OrderBy(o => o.OrderId).Select(o => o.OrderId).ToListAsync(ct);

			var found = 0;
			foreach (var id in ids)
			{
				try
				{
					if (await _payments.CheckMissedAsync(id, ct) == MissedPayment.Found) found++;
				}
				catch (Exception ex) when (ex is not OperationCanceledException)
				{
					_logger.LogError(ex, "訂單 {OrderId} 取消後確認付款失敗，下一輪再試", id);
				}
			}
			return found;
		}

		public async Task<int> CancelOverdueAsync(CancellationToken ct = default)
		{
			if (_settings.UnpaidCancelDays <= 0) return 0;

			var cancelled = 0;
			var deadline = TaiwanTime.Now.AddDays(-_settings.UnpaidCancelDays);
			var overdue = Unpaid().Where(o => o.CreatedDate < deadline);
			foreach (var (id, created) in await overdue.OrderBy(o => o.OrderId).Select(o => new ValueTuple<int, DateTime>(o.OrderId, o.CreatedDate)).ToListAsync(ct))
			{
				try
				{
					// 可能付過了，只是沒有收到通知。查到已付款的，下面再確認時就不會取消
					if (await _payments.CheckMissedAsync(id, ct) == MissedPayment.Unknown && created > deadline.AddDays(-MaxExtraDays))
					{
						_logger.LogWarning("訂單 {OrderId} 超過付款期限，但是向綠界查不到結果，先不取消", id);
						continue;
					}
					cancelled += await _db.InTransactionAsync(async () =>
					{
						var order = (await LockAsync([id], ct)).FirstOrDefault();
						// 列出來之後可能剛好付款或被改狀態，鎖住再確認一次
						if (order == null || !await overdue.AnyAsync(o => o.OrderId == id, ct)) return 0;
						await ApplyAsync(order, StateOf(order), OrderStatusField.Order, OrderStatuses.Cancelled, null, AuditInfoDto.SystemUserId, ct);
						await _db.SaveChangesAsync(ct);
						return 1;
					}, ct);
				}
				catch (Exception ex) when (ex is not OperationCanceledException)
				{
					_logger.LogError(ex, "訂單 {OrderId} 超過付款期限，自動取消失敗，下一輪再試", id);
				}
			}
			return cancelled;
		}

		// 已授權的款項還會請款，不算沒付款。金額對不上的付款通知不會改訂單狀態，但錢已經收了，也不能取消
		private IQueryable<OrdOrder> Unpaid()
			=> _db.OrdOrders.AsNoTracking().Where(o =>
				(o.PaymentStatus == PaymentStatuses.Pending || o.PaymentStatus == PaymentStatuses.Failed)
				&& ShippingStatuses.BeforeShipment.Contains(o.ShippingStatusId)
				&& (o.OrderStatusId == OrderStatuses.Pending || o.OrderStatusId == OrderStatuses.Confirmed || o.OrderStatusId == OrderStatuses.Processing)
				&& !o.OrdPayments.Any(p => p.Status != PaymentStatuses.Pending && p.Status != PaymentStatuses.Failed && !p.SimulatePaid)
				&& !_db.OrdEcpayReturnNotifications.Any(n => (n.MerchantTradeNo == o.OrderNo || n.MerchantTradeNo.StartsWith(o.OrderNo + OrderNumbers.RetryMark)) && n.RtnCode == 1 && n.SimulatePaid != true));

		public async Task SetVisibleAsync(int orderId, bool visible, CancellationToken ct = default)
		{
			var updated = await _db.OrdOrders.Where(o => o.OrderId == orderId)
				.ExecuteUpdateAsync(set => set.SetProperty(o => o.IsVisibleToMember, visible).SetProperty(o => o.RevisedDate, TaiwanTime.Now), ct);
			if (updated == 0) throw new UserFacingException(NotFound);
		}

		#endregion
	}
}
