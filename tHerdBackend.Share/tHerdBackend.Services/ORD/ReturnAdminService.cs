using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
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
	public class ReturnAdminService : IReturnAdminService
	{
		private const string NotFound = "找不到這張申請，請重新整理";

		private readonly tHerdDBContext _db;
		private readonly IOrderAdminService _orders;
		private readonly IStockService _stock;
		private readonly MemberRankService _ranks;
		private readonly ILogger<ReturnAdminService> _logger;
		private OrderCodeBook? _codes;

		public ReturnAdminService(tHerdDBContext db, IOrderAdminService orders, IStockService stock, MemberRankService ranks, ILogger<ReturnAdminService> logger)
		{
			_db = db;
			_orders = orders;
			_stock = stock;
			_ranks = ranks;
			_logger = logger;
		}

		private async Task<OrderCodeBook> CodesAsync(CancellationToken ct) => _codes ??= await OrderCodeBook.LoadAsync(_db, ct);

		private static string ScopeText(OrderCodeBook codes, string scope)
			=> codes.Text(ReturnCodes.ScopeCodeId, ReturnCodes.IsWholeOrder(scope) ? ReturnCodes.ScopeOrder : ReturnCodes.ScopeItems);

		#region 查詢

		public async Task<(int Total, int Filtered, List<ReturnRowDto> Rows, Dictionary<string, int> Counts)> GetListAsync(ReturnFilter filter, ListQuery list, CancellationToken ct = default)
		{
			var query = _db.OrdReturnRequests.AsNoTracking();
			var total = await query.CountAsync(ct);
			if (!string.IsNullOrEmpty(filter.Type)) query = query.Where(r => r.RequestType == filter.Type);
			var keyword = filter.Keyword?.Trim();
			if (!string.IsNullOrEmpty(keyword)) query = query.Where(r => r.RmaId.Contains(keyword) || r.Order.OrderNo.Contains(keyword));

			var found = (await query.GroupBy(r => r.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct))
				.ToDictionary(g => g.Status.ToLowerInvariant(), g => g.Count);
			var counts = ReturnStatuses.All.ToDictionary(s => s, s => found.GetValueOrDefault(s));
			counts[ReturnFilter.AllTab] = found.Values.Sum();
			counts[ReturnFilter.TodoTab] = counts[ReturnStatuses.Pending] + counts[ReturnStatuses.Review];

			if (filter.Tab == ReturnFilter.TodoTab)
				query = query.Where(r => r.Status == ReturnStatuses.Pending || r.Status == ReturnStatuses.Review);
			else if (ReturnStatuses.All.Contains(filter.Tab))
				query = query.Where(r => r.Status == filter.Tab);

			var sorted = list.SortBy == "orderNo"
				? query.Sort(r => r.Order.OrderNo, list.Descending)
				: query.Sort(r => r.CreatedDate, list.SortBy != "createdDate" || list.Descending);
			var rows = await sorted.ThenByDescending(r => r.ReturnRequestId)
				.Skip(list.Start).Take(list.Length)
				.Select(r => new
				{
					r.ReturnRequestId,
					r.RmaId,
					r.Order.OrderNo,
					MemberName = _db.AspNetUsers.Where(u => u.UserNumberId == r.Order.UserNumberId).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
					r.RequestType,
					r.RefundScope,
					r.Status,
					r.CreatedDate
				})
				.ToListAsync(ct);

			var codes = await CodesAsync(ct);
			return (total, await query.CountAsync(ct), rows.ConvertAll(r => new ReturnRowDto
			{
				ReturnRequestId = r.ReturnRequestId,
				RmaId = r.RmaId,
				OrderNo = r.OrderNo,
				MemberName = r.MemberName,
				TypeText = codes.Text(ReturnCodes.TypeCodeId, r.RequestType),
				ScopeText = ScopeText(codes, r.RefundScope),
				Status = r.Status.ToLowerInvariant(),
				StatusText = codes.Text(ReturnStatuses.CodeId, r.Status),
				CreatedDate = r.CreatedDate
			}), counts);
		}

		public async Task<ReturnDetailsDto?> GetDetailsAsync(int id, CancellationToken ct = default)
		{
			var request = await _db.OrdReturnRequests.AsNoTracking()
				.Where(r => r.ReturnRequestId == id)
				.Select(r => new
				{
					Row = r,
					r.AttachmentUrl.FileUrl,
					r.Order.PaymentStatus,
					r.Order.ShippingStatusId,
					r.Order.OrderStatusId,
					ReviewerName = _db.AspNetUsers.Where(u => u.UserNumberId == r.Reviewer).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
					Items = r.OrdReturnItems.OrderBy(i => i.RmaItemId).Select(i => new
					{
						i.RmaItemId,
						i.OrderItem.Product.ProductName,
						i.OrderItem.Sku.SpecCode,
						i.OrderItemId,
						i.OrderItem.SkuId,
						OrderedQty = i.OrderItem.Qty,
						i.Qty,
						i.ApprovedQty,
						i.RefundQty,
						i.ReshipQty,
						i.RefundUnitAmount
					}).ToList()
				})
				.FirstOrDefaultAsync(ct);
			if (request == null) return null;

			var row = request.Row;
			var codes = await CodesAsync(ct);
			var order = (await _orders.GetDetailsAsync([row.OrderId], ct))[0];
			var refunds = await RefundBasisAsync(row.OrderId, id, ct);
			var details = new ReturnDetailsDto
			{
				ReturnRequestId = id,
				RmaId = row.RmaId,
				RequestType = row.RequestType.ToLowerInvariant(),
				TypeText = codes.Text(ReturnCodes.TypeCodeId, row.RequestType),
				ScopeText = ScopeText(codes, row.RefundScope),
				IsWholeOrder = ReturnCodes.IsWholeOrder(row.RefundScope),
				Status = row.Status.ToLowerInvariant(),
				StatusText = codes.Text(ReturnStatuses.CodeId, row.Status),
				ReasonText = codes.ReturnReasonText(row.ReasonCode, row.ReasonText),
				AttachmentUrl = request.FileUrl,
				CreatedDate = row.CreatedDate,
				Reviewer = row.Reviewer == null ? null : AuditInfoDto.Person(row.Reviewer, request.ReviewerName),
				ReviewedDate = row.ReviewedDate,
				ReviewComment = row.ReviewComment,
				Handling = row.Status.ToLowerInvariant() switch
				{
					ReturnStatuses.Refunding => ReturnCodes.Refund,
					ReturnStatuses.Reshipping => ReturnCodes.Reship,
					_ => request.Items.Any(i => i.RefundQty > 0) ? ReturnCodes.Refund : request.Items.Any(i => i.ReshipQty > 0) ? ReturnCodes.Reship : null
				},
				WhyNotApprove = ReturnPolicy.WhyNotApprove(new OrderState(request.PaymentStatus, request.ShippingStatusId, request.OrderStatusId)),
				Order = order,
				Items = request.Items.ConvertAll(i => new ReturnItemRowDto
				{
					RmaItemId = i.RmaItemId,
					ProductName = i.ProductName,
					SpecCode = i.SpecCode,
					OrderedQty = i.OrderedQty,
					Qty = i.Qty,
					ApprovedQty = i.ApprovedQty,
					RefundAmount = i.RefundUnitAmount is { } unit ? AmountOf(unit, i.ApprovedQty) : refunds[i.OrderItemId].AmountOf(i.ApprovedQty),
					RefundAmounts = Enumerable.Range(0, i.Qty + 1).Select(refunds[i.OrderItemId].AmountOf).ToList()
				}),
				Restock = await RestockRowsAsync(row, ct),
				Reshipped = await ReshippedRowsAsync(row, ct)
			};
			if (details.CanReview)
			{
				var sellable = await SellableQtyAsync(request.Items.Select(i => i.SkuId), ct);
				foreach (var (item, dto) in request.Items.Zip(details.Items)) dto.SellableQty = sellable[item.SkuId];
			}
			return details;
		}

		/// <summary>規格現在可以出貨的件數，不含已過期的批號</summary>
		private Task<Dictionary<int, int>> SellableQtyAsync(IEnumerable<int> skuIds, CancellationToken ct)
			=> _db.ProdProductSkus.AsNoTracking().Where(s => skuIds.Contains(s.SkuId))
				.SelectSaleInfo(TaiwanTime.Now)
				.Select(s => new { s.SkuId, s.SellableQty })
				.ToDictionaryAsync(s => s.SkuId, s => Math.Max(0, s.SellableQty), ct);

		/// <summary>這次核准扣掉的庫存。會員要等前一張申請處理完才能再申請，所以審核之後的補寄出庫都是這一張的</summary>
		private async Task<List<ReturnReshipRowDto>> ReshippedRowsAsync(OrdReturnRequest request, CancellationToken ct)
		{
			if (!OrderState.Is(request.Status, ReturnStatuses.Reshipping)) return [];
			return await _db.SupStockHistories.AsNoTracking()
				.Where(h => h.ChangeType == StockMovementTypes.Reship && h.OrderItem.OrderId == request.OrderId && h.RevisedDate >= request.ReviewedDate)
				.OrderBy(h => h.StockHistoryId)
				.Select(h => new ReturnReshipRowDto(h.OrderItem.Product.ProductName, h.OrderItem.Sku.SpecCode, h.StockBatch.BatchNumber, h.ChangeQty ?? 0))
				.ToListAsync(ct);
		}

		/// <summary>退款結案時可以加回庫存的商品。還沒出貨的訂單沒有東西退回來；其他申請已經退過的件數要扣掉</summary>
		private async Task<List<ReturnRestockRowDto>> RestockRowsAsync(OrdReturnRequest request, CancellationToken ct)
		{
			if (!OrderState.Is(request.Status, ReturnStatuses.Refunding)) return [];

			var isWholeOrder = ReturnCodes.IsWholeOrder(request.RefundScope);
			var items = await _db.OrdOrderItems.AsNoTracking()
				.Where(i => i.OrderId == request.OrderId && !ShippingStatuses.BeforeShipment.Contains(i.Order.ShippingStatusId))
				.OrderBy(i => i.OrderItemId)
				.Select(i => new
				{
					i.OrderItemId,
					i.SkuId,
					i.Product.ProductName,
					i.Sku.SpecCode,
					i.Qty,
					Approved = i.OrdReturnItems.Where(r => r.ReturnRequestId == request.ReturnRequestId).Sum(r => r.ApprovedQty),
					ReturnedBefore = i.OrdReturnItems.Where(r => r.ReturnRequestId != request.ReturnRequestId && r.ReturnRequest.Status != ReturnStatuses.Rejected).Sum(r => r.RefundQty)
				})
				.ToListAsync(ct);
			return items
				.Select(i => new ReturnRestockRowDto(i.OrderItemId, i.SkuId, i.ProductName, i.SpecCode,
					Math.Min(isWholeOrder ? i.Qty : i.Approved, i.Qty - i.ReturnedBefore)))
				.Where(i => i.MaxQty > 0)
				.ToList();
		}

		/// <summary>訂單的一項商品實付多少、之前退過多少。最後一件補上尾差，全部退完剛好是實付的金額</summary>
		private sealed record RefundBasis(decimal Paid, int Qty, int RefundedQty, decimal Refunded)
		{
			public decimal AmountOf(int qty)
			{
				var left = Math.Max(Paid - Refunded, 0);
				if (qty <= 0) return 0;
				return RefundedQty + qty >= Qty ? left : Math.Min(Math.Round(Paid * qty / Qty, 0, MidpointRounding.AwayFromZero), left);
			}
		}

		// 資料庫存的是單價（兩位小數），除不盡時乘回來要四捨五入到元
		private static decimal AmountOf(decimal unit, int qty) => Math.Round(unit * qty, 0, MidpointRounding.AwayFromZero);

		/// <summary>
		/// 訂單的每項商品該怎麼退，requestId 是正在處理、不算在「之前退過」裡的申請。
		/// 品牌折扣照結帳時記在每項商品上的折扣算；優惠券折在整張訂單上，按比例分到每項商品
		/// </summary>
		private async Task<Dictionary<int, RefundBasis>> RefundBasisAsync(int orderId, int requestId, CancellationToken ct)
		{
			var order = await _db.OrdOrders.AsNoTracking().Where(o => o.OrderId == orderId)
				.Select(o => new
				{
					o.Subtotal,
					o.DiscountTotal,
					Items = o.OrdOrderItems.OrderBy(i => i.OrderItemId).Select(i => new
					{
						i.OrderItemId,
						i.UnitPrice,
						i.Qty,
						Before = i.OrdReturnItems.Where(r => r.ReturnRequestId != requestId && r.ReturnRequest.Status != ReturnStatuses.Rejected && r.RefundQty > 0)
							.Select(r => new { r.RefundQty, r.RefundUnitAmount }).ToList(),
						BrandRate = i.OrdOrderItemAdjustments.Where(a => a.Kind == AdjustmentKinds.Brand).Select(a => a.DiscountRate).FirstOrDefault()
					}).ToList()
				})
				.FirstAsync(ct);
			var hasBrandDiscount = order.Items.Exists(i => i.BrandRate != null);
			var paidRate = order.Subtotal > 0 ? 1 - Math.Clamp(order.DiscountTotal / order.Subtotal, 0, 1) : 1;
			var paid = hasBrandDiscount
				? order.Items.ConvertAll(i => BrandPricing.UnitPrice(i.UnitPrice, i.BrandRate ?? 1) * i.Qty)
				: Allocate(order.Items.ConvertAll(i => i.UnitPrice * i.Qty * paidRate));
			return order.Items.Zip(paid).ToDictionary(i => i.First.OrderItemId, i => new RefundBasis(i.Second, i.First.Qty,
				i.First.Before.Sum(r => r.RefundQty), i.First.Before.Sum(r => AmountOf(r.RefundUnitAmount ?? 0, r.RefundQty))));
		}

		/// <summary>每一項都取整數，而且加起來等於總額四捨五入：先捨去小數，差的幾元給小數最大的幾項</summary>
		private static List<decimal> Allocate(List<decimal> amounts)
		{
			var result = amounts.ConvertAll(Math.Floor);
			var rest = (int)(Math.Round(amounts.Sum(), 0, MidpointRounding.AwayFromZero) - result.Sum());
			foreach (var index in Enumerable.Range(0, amounts.Count).OrderByDescending(i => amounts[i] - result[i]).Take(rest)) result[index]++;
			return result;
		}

		#endregion

		#region 審核與結案

		public Task<(string Message, List<FieldError> Errors)> ReviewAsync(ReturnReviewDto form, int userId, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				var request = await LockAsync(form.ReturnRequestId, ct);
				if (!OrderState.Is(request.Status, ReturnStatuses.Pending) && !OrderState.Is(request.Status, ReturnStatuses.Review))
					throw await AlreadyHandledAsync(request, ct);

				var now = TaiwanTime.Now;
				var message = "已駁回，會員在前台看得到審核意見";
				if (!form.Approve && string.IsNullOrWhiteSpace(form.Comment))
					return ("", [new FieldError(nameof(form.Comment), "駁回請寫下原因，會員會看到")]);
				if (form.Approve)
				{
					(message, var errors) = await ApproveAsync(request, form, userId, now, ct);
					if (errors.Count > 0) return ("", errors);
				}
				else
				{
					request.Status = ReturnStatuses.Rejected;
				}

				request.ReviewComment = string.IsNullOrWhiteSpace(form.Comment) ? null : form.Comment.Trim();
				request.Reviewer = userId;
				request.ReviewedDate = now;
				request.RevisedDate = now;
				await _db.SaveChangesAsync(ct);
				return (message, new List<FieldError>());
			}, ct);

		private async Task<(string Message, List<FieldError> Errors)> ApproveAsync(OrdReturnRequest request, ReturnReviewDto form, int userId, DateTime now, CancellationToken ct)
		{
			// 和訂單改狀態互相等待，才不會一邊核准退款、一邊改成已退款
			var order = await _db.OrdOrders.FromSql($"SELECT * FROM ORD_Order WITH (UPDLOCK) WHERE OrderId = {request.OrderId}").AsNoTracking().FirstAsync(ct);
			var state = new OrderState(order.PaymentStatus, order.ShippingStatusId, order.OrderStatusId);
			if (ReturnPolicy.WhyNotApprove(state) is { } whyNot) throw new UserFacingException(whyNot);

			var errors = new List<FieldError>();
			if (form.Handling is not (ReturnCodes.Refund or ReturnCodes.Reship))
			{
				errors.Add(new FieldError(nameof(form.Handling), "請選擇處理方式"));
				return ("", errors);
			}
			var isRefund = form.Handling == ReturnCodes.Refund;
			if (!OrderState.Is(request.RequestType, form.Handling) && string.IsNullOrWhiteSpace(form.Comment))
				errors.Add(new FieldError(nameof(form.Comment), $"會員申請的是{(isRefund ? "補寄" : "退款")}，改成{(isRefund ? "退款" : "補寄")}請寫下原因"));

			if (!isRefund && state.IsBeforeShipment)
				errors.Add(new FieldError(nameof(form.Handling), "訂單還沒出貨，直接出貨就可以，不用補寄"));

			var isWholeOrder = ReturnCodes.IsWholeOrder(request.RefundScope);
			var items = isWholeOrder ? [] : await _db.OrdReturnItems.Include(i => i.OrderItem).Where(i => i.ReturnRequestId == request.ReturnRequestId).ToListAsync(ct);
			if (!isWholeOrder) errors.AddRange(await CheckItemsAsync(items, form, ct));
			if (errors.Count > 0) return ("", errors);

			List<ReshipItem> reship = isRefund ? [] : isWholeOrder ? await WholeOrderReshipAsync(request, ct) : ItemsReship(items, form);
			if (!isRefund) errors.AddRange(await CheckReshipAsync(reship, ct));
			if (errors.Count > 0) return ("", errors);

			string message;
			if (isWholeOrder)
			{
				message = isRefund ? $"已核准整筆退款，訂單實付 {(order.Subtotal - order.DiscountTotal + order.ShippingFee).ToMoney()}" : "已核准整筆補寄";
			}
			else
			{
				var refunds = await RefundBasisAsync(order.OrderId, request.ReturnRequestId, ct);
				decimal amount = 0;
				foreach (var item in items)
				{
					item.ApprovedQty = form.Items.First(i => i.RmaItemId == item.RmaItemId).ApprovedQty!.Value;
					item.RefundQty = isRefund ? item.ApprovedQty : 0;
					item.ReshipQty = isRefund ? 0 : item.ApprovedQty;
					var refund = refunds[item.OrderItemId].AmountOf(item.RefundQty);
					item.RefundUnitAmount = item.RefundQty > 0 ? Math.Round(refund / item.RefundQty, 2, MidpointRounding.AwayFromZero) : null;
					item.RevisedDate = now;
					amount += refund;
				}
				var qty = items.Sum(i => i.ApprovedQty);
				message = isRefund ? $"已核准退款 {qty} 件，應退 {amount.ToMoney()}" : "已核准補寄";
			}
			if (!isRefund) message += $"，庫存扣掉 {await DeductReshipAsync(request, reship, userId, ct)} 件";

			request.Status = isRefund ? ReturnStatuses.Refunding : ReturnStatuses.Reshipping;
			return (message, errors);
		}

		private async Task<List<FieldError>> CheckItemsAsync(List<OrdReturnItem> items, ReturnReviewDto form, CancellationToken ct)
		{
			if (items.Count == 0) throw new UserFacingException("這張申請沒有任何品項，資料不完整，不能核准");

			// 同一項商品在其他申請退掉的件數要扣掉。補寄的不扣：補寄來的商品有問題，會員可以再申請
			var orderItemIds = items.Select(i => i.OrderItemId).ToList();
			var refunded = await _db.OrdReturnItems
				.Where(i => orderItemIds.Contains(i.OrderItemId) && i.ReturnRequestId != form.ReturnRequestId && i.ReturnRequest.Status != ReturnStatuses.Rejected)
				.GroupBy(i => i.OrderItemId)
				.Select(g => new { g.Key, Qty = g.Sum(i => i.RefundQty) })
				.ToDictionaryAsync(g => g.Key, g => g.Qty, ct);

			var errors = new List<FieldError>();
			foreach (var item in items)
			{
				var index = form.Items.FindIndex(i => i.RmaItemId == item.RmaItemId);
				if (index < 0) throw new UserFacingException("這張申請的品項有變動，請關掉視窗重新打開");
				var most = Math.Min(item.Qty, item.OrderItem.Qty - refunded.GetValueOrDefault(item.OrderItemId));
				if (form.Items[index].ApprovedQty is not { } qty || qty < 0 || qty > most)
					errors.Add(new FieldError($"Items[{index}].ApprovedQty", $"請填 0 到 {Math.Max(most, 0)}"));
			}
			if (errors.Count == 0 && form.Items.All(i => i.ApprovedQty is null or 0))
				errors.Add(new FieldError("Items[0].ApprovedQty", "全部都不核可的話，請按駁回"));
			return errors;
		}

		/// <summary>要補寄的一項商品。庫存不夠時錯誤顯示在 Field，那個欄位看不出是哪項商品的才有 ProductName</summary>
		private sealed record ReshipItem(int OrderItemId, int SkuId, int Qty, string Field, string? ProductName = null);

		private static List<ReshipItem> ItemsReship(List<OrdReturnItem> items, ReturnReviewDto form)
			=> items.Select(item => (Item: item, Index: form.Items.FindIndex(i => i.RmaItemId == item.RmaItemId)))
				.Select(i => new ReshipItem(i.Item.OrderItemId, i.Item.OrderItem.SkuId, form.Items[i.Index].ApprovedQty!.Value, $"Items[{i.Index}].ApprovedQty"))
				.Where(i => i.Qty > 0)
				.ToList();

		/// <summary>整筆補寄要寄出的商品，之前已經退款的件數不再寄</summary>
		private async Task<List<ReshipItem>> WholeOrderReshipAsync(OrdReturnRequest request, CancellationToken ct)
		{
			var items = await _db.OrdOrderItems.AsNoTracking()
				.Where(i => i.OrderId == request.OrderId)
				.OrderBy(i => i.OrderItemId)
				.Select(i => new
				{
					i.OrderItemId,
					i.SkuId,
					i.Product.ProductName,
					Qty = i.Qty - i.OrdReturnItems.Where(r => r.ReturnRequestId != request.ReturnRequestId && r.ReturnRequest.Status != ReturnStatuses.Rejected).Sum(r => r.RefundQty)
				})
				.ToListAsync(ct);
			return items.Where(i => i.Qty > 0)
				.Select(i => new ReshipItem(i.OrderItemId, i.SkuId, i.Qty, nameof(ReturnReviewDto.Handling), i.ProductName))
				.ToList();
		}

		private async Task<List<FieldError>> CheckReshipAsync(List<ReshipItem> reship, CancellationToken ct)
		{
			if (reship.Count == 0) return [new FieldError(nameof(ReturnReviewDto.Handling), "這張訂單沒有可以補寄的商品")];

			var left = await SellableQtyAsync(reship.Select(i => i.SkuId), ct);
			var shortages = new List<(string Field, string Text)>();
			foreach (var item in reship)
			{
				if (left[item.SkuId] < item.Qty)
					shortages.Add((item.Field, $"{(item.ProductName == null ? "" : $"「{item.ProductName}」")}庫存只剩 {left[item.SkuId]} 件"));
				left[item.SkuId] = Math.Max(0, left[item.SkuId] - item.Qty);
			}
			return shortages.GroupBy(s => s.Field, s => s.Text)
				.Select(g => new FieldError(g.Key, $"{string.Join('、', g)}，不夠補寄"))
				.ToList();
		}

		private async Task<int> DeductReshipAsync(OrdReturnRequest request, List<ReshipItem> reship, int userId, CancellationToken ct)
		{
			var no = NoOf(request);
			await _stock.ReshipAsync(reship.ConvertAll(i => new OrderStockLine(i.OrderItemId, i.SkuId, i.Qty)), userId, $"補寄申請 {no}", ct);
			foreach (var item in reship)
				_logger.LogInformation("補寄申請 {ReturnRequestId} 扣庫存：SKU {SkuId} 共 {Qty} 件，審核人 {UserId}", request.ReturnRequestId, item.SkuId, item.Qty, userId);
			return reship.Sum(i => i.Qty);
		}

		public Task<(string Message, List<FieldError> Errors)> CompleteAsync(ReturnCompleteDto form, int userId, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				await _ranks.LockMembersAsync(await _db.OrdReturnRequests.Where(r => r.ReturnRequestId == form.ReturnRequestId).Select(r => r.OrderId).ToListAsync(ct), ct);
				var request = await LockAsync(form.ReturnRequestId, ct);
				var isRefund = OrderState.Is(request.Status, ReturnStatuses.Refunding);
				if (!isRefund && !OrderState.Is(request.Status, ReturnStatuses.Reshipping)) throw await AlreadyHandledAsync(request, ct);

				var (restock, errors) = CheckRestock(await RestockRowsAsync(request, ct), form);
				if (errors.Count > 0) return ("", errors);

				request.Status = ReturnStatuses.Done;
				request.RevisedDate = TaiwanTime.Now;
				await _db.SaveChangesAsync(ct);

				var message = "已結案";
				if (isRefund && await AfterRefundAsync(request, userId, ct) is { } result) message += $"，{result.Replace("\n", "，")}";
				if (restock.Count > 0) message += $"。已加回庫存 {await RestockAsync(request, restock, userId, ct)} 件";
				return (message, errors);
			}, ct);

		/// <summary>
		/// 退款結案後，訂單付款狀態與會員等級的變動；都沒有變時是 null。
		/// 整筆退款才能確定訂單的款項全部退了；只退部分品項時，付款狀態維持已付款
		/// </summary>
		private async Task<string?> AfterRefundAsync(OrdReturnRequest request, int userId, CancellationToken ct)
		{
			var order = await _db.OrdOrders.Where(o => o.OrderId == request.OrderId).Select(o => new { o.UserNumberId, o.PaymentStatus }).FirstAsync(ct);
			if (!ReturnCodes.IsWholeOrder(request.RefundScope)) return await _ranks.RefreshAsync(order.UserNumberId, ct);
			if (!OrderState.Is(order.PaymentStatus, PaymentStatuses.Paid) && !OrderState.Is(order.PaymentStatus, PaymentStatuses.Refunding)) return null;
			return await _orders.ChangeStatusAsync(new OrderStatusChangeDto
			{
				OrderId = request.OrderId,
				Field = OrderStatusField.Payment,
				From = order.PaymentStatus,
				To = PaymentStatuses.Refunded,
				Reason = $"退貨申請 {NoOf(request)} 整筆退款結案"
			}, userId, ct);
		}

		private static (List<(ReturnRestockRowDto Row, int Qty)> Restock, List<FieldError> Errors) CheckRestock(List<ReturnRestockRowDto> rows, ReturnCompleteDto form)
		{
			var restock = new List<(ReturnRestockRowDto, int)>();
			var errors = new List<FieldError>();
			for (var index = 0; index < form.Restock.Count; index++)
			{
				var input = form.Restock[index];
				if (!input.Sellable) continue;
				// 用過的從清單拿掉，同一項商品送來兩次也只會加回一次
				var row = rows.Find(r => r.OrderItemId == input.OrderItemId)
					?? throw new UserFacingException("退回的商品有變動，請關掉視窗重新打開");
				rows.Remove(row);
				if (input.Qty is { } qty && qty >= 1 && qty <= row.MaxQty) restock.Add((row, qty));
				else errors.Add(new FieldError($"Restock[{index}].Qty", $"請填 1 到 {row.MaxQty}"));
			}
			return (restock, errors);
		}

		private async Task<int> RestockAsync(OrdReturnRequest request, List<(ReturnRestockRowDto Row, int Qty)> restock, int userId, CancellationToken ct)
		{
			var no = NoOf(request);
			await _stock.ReturnAsync(restock.ConvertAll(r => new OrderStockLine(r.Row.OrderItemId, r.Row.SkuId, r.Qty)), userId, $"退貨申請 {no}", ct);
			foreach (var (row, qty) in restock)
				_logger.LogInformation("退貨申請 {ReturnRequestId} 加回庫存：SKU {SkuId} 共 {Qty} 件，處理人 {UserId}", request.ReturnRequestId, row.SkuId, qty, userId);
			return restock.Sum(r => r.Qty);
		}

		/// <summary>早期的申請沒有申請編號，用流水號</summary>
		private static string NoOf(OrdReturnRequest request) => request.RmaId ?? request.ReturnRequestId.ToString();

		private async Task<OrdReturnRequest> LockAsync(int id, CancellationToken ct)
			=> await _db.OrdReturnRequests
				.FromSql($"SELECT * FROM ORD_ReturnRequest WITH (UPDLOCK) WHERE ReturnRequestId = {id}")
				.FirstOrDefaultAsync(ct)
				?? throw new UserFacingException(NotFound);

		private async Task<UserFacingException> AlreadyHandledAsync(OrdReturnRequest request, CancellationToken ct)
			=> new($"這張申請現在是「{(await CodesAsync(ct)).Text(ReturnStatuses.CodeId, request.Status)}」，不能這樣處理，請重新整理");

		#endregion
	}
}
