using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.DBSetting;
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
					ReviewerName = _db.AspNetUsers.Where(u => u.UserNumberId == r.Reviewer).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
					Items = r.OrdReturnItems.OrderBy(i => i.RmaItemId).Select(i => new
					{
						i.RmaItemId,
						i.OrderItem.Product.ProductName,
						i.OrderItem.Sku.SpecCode,
						i.OrderItemId,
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
			var refundUnits = await RefundUnitsAsync(row.OrderId, ct);
			return new ReturnDetailsDto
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
				Handling = request.Items.Any(i => i.RefundQty > 0) ? ReturnCodes.Refund
					: request.Items.Any(i => i.ReshipQty > 0) ? ReturnCodes.Reship
					: row.Status.ToLowerInvariant() switch { ReturnStatuses.Refunding => ReturnCodes.Refund, ReturnStatuses.Reshipping => ReturnCodes.Reship, _ => null },
				Order = order,
				Items = request.Items.ConvertAll(i => new ReturnItemRowDto
				{
					RmaItemId = i.RmaItemId,
					ProductName = i.ProductName,
					SpecCode = i.SpecCode,
					OrderedQty = i.OrderedQty,
					Qty = i.Qty,
					ApprovedQty = i.ApprovedQty,
					RefundUnitAmount = i.RefundUnitAmount ?? refundUnits[i.OrderItemId]
				}),
				Restock = await RestockRowsAsync(row, ct)
			};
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

		/// <summary>
		/// 訂單的每項商品退一件該退多少，四捨五入到元。
		/// 品牌折扣只扣有打折的品牌，和結帳同一個算法；優惠券折在整張訂單上，按比例扣
		/// </summary>
		private async Task<Dictionary<int, decimal>> RefundUnitsAsync(int orderId, CancellationToken ct)
		{
			var order = await _db.OrdOrders.AsNoTracking().Where(o => o.OrderId == orderId)
				.Select(o => new
				{
					o.Subtotal,
					o.DiscountTotal,
					Brands = o.OrdOrderAdjustments.Where(a => a.BrandId != null && a.DiscountRate != null).Select(a => new { a.BrandId, a.DiscountRate }).ToList(),
					Items = o.OrdOrderItems.Select(i => new { i.OrderItemId, i.UnitPrice, i.Product.BrandId }).ToList()
				})
				.FirstAsync(ct);
			var rates = order.Brands.ToDictionary(b => b.BrandId!.Value, b => b.DiscountRate!.Value);
			var paidRate = order.Subtotal > 0 ? 1 - Math.Clamp(order.DiscountTotal / order.Subtotal, 0, 1) : 1;
			return order.Items.ToDictionary(i => i.OrderItemId, i => rates.Count > 0
				? BrandPricing.UnitPrice(i.UnitPrice, rates.GetValueOrDefault(i.BrandId, 1))
				: Math.Round(i.UnitPrice * paidRate, 0, MidpointRounding.AwayFromZero));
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
					(message, var errors) = await ApproveAsync(request, form, now, ct);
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

		private async Task<(string Message, List<FieldError> Errors)> ApproveAsync(OrdReturnRequest request, ReturnReviewDto form, DateTime now, CancellationToken ct)
		{
			var errors = new List<FieldError>();
			if (form.Handling is not (ReturnCodes.Refund or ReturnCodes.Reship))
			{
				errors.Add(new FieldError(nameof(form.Handling), "請選擇處理方式"));
				return ("", errors);
			}
			var isRefund = form.Handling == ReturnCodes.Refund;
			if (!OrderState.Is(request.RequestType, form.Handling) && string.IsNullOrWhiteSpace(form.Comment))
				errors.Add(new FieldError(nameof(form.Comment), $"會員申請的是{(isRefund ? "補寄" : "退款")}，改成{(isRefund ? "退款" : "補寄")}請寫下原因"));

			var order = await _db.OrdOrders.AsNoTracking().FirstAsync(o => o.OrderId == request.OrderId, ct);
			string message;
			if (ReturnCodes.IsWholeOrder(request.RefundScope))
			{
				message = isRefund ? $"已核准整筆退款，訂單實付 {(order.Subtotal - order.DiscountTotal + order.ShippingFee).ToMoney()}" : "已核准整筆補寄";
			}
			else
			{
				var items = await _db.OrdReturnItems.Include(i => i.OrderItem).Where(i => i.ReturnRequestId == request.ReturnRequestId).ToListAsync(ct);
				errors.AddRange(await CheckItemsAsync(items, form, ct));
				if (errors.Count > 0) return ("", errors);

				var refundUnits = await RefundUnitsAsync(order.OrderId, ct);
				decimal amount = 0;
				foreach (var item in items)
				{
					item.ApprovedQty = form.Items.First(i => i.RmaItemId == item.RmaItemId).ApprovedQty!.Value;
					item.RefundQty = isRefund ? item.ApprovedQty : 0;
					item.ReshipQty = isRefund ? 0 : item.ApprovedQty;
					item.RefundUnitAmount = isRefund ? refundUnits[item.OrderItemId] : null;
					item.RevisedDate = now;
					amount += item.RefundQty * (item.RefundUnitAmount ?? 0);
				}
				var qty = items.Sum(i => i.ApprovedQty);
				message = isRefund ? $"已核准退款 {qty} 件，應退 {amount.ToMoney()}" : $"已核准補寄 {qty} 件";
			}

			request.Status = isRefund ? ReturnStatuses.Refunding : ReturnStatuses.Reshipping;
			return (message, errors);
		}

		private async Task<List<FieldError>> CheckItemsAsync(List<OrdReturnItem> items, ReturnReviewDto form, CancellationToken ct)
		{
			if (items.Count == 0) throw new UserFacingException("這張申請沒有任何品項，資料不完整，不能核准");

			// 同一張訂單的其他申請已經核可的件數，加起來不能超過當初買的
			var orderItemIds = items.Select(i => i.OrderItemId).ToList();
			var others = await _db.OrdReturnItems
				.Where(i => orderItemIds.Contains(i.OrderItemId) && i.ReturnRequestId != form.ReturnRequestId && i.ReturnRequest.Status != ReturnStatuses.Rejected)
				.GroupBy(i => i.OrderItemId)
				.Select(g => new { g.Key, Qty = g.Sum(i => i.ApprovedQty) })
				.ToDictionaryAsync(g => g.Key, g => g.Qty, ct);

			var errors = new List<FieldError>();
			foreach (var item in items)
			{
				var index = form.Items.FindIndex(i => i.RmaItemId == item.RmaItemId);
				if (index < 0) throw new UserFacingException("這張申請的品項有變動，請關掉視窗重新打開");
				var most = Math.Min(item.Qty, item.OrderItem.Qty - others.GetValueOrDefault(item.OrderItemId));
				if (form.Items[index].ApprovedQty is not { } qty || qty < 0 || qty > most)
					errors.Add(new FieldError($"Items[{index}].ApprovedQty", $"請填 0 到 {Math.Max(most, 0)}"));
			}
			if (errors.Count == 0 && form.Items.All(i => i.ApprovedQty is null or 0))
				errors.Add(new FieldError("Items[0].ApprovedQty", "全部都不核可的話，請按駁回"));
			return errors;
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
				To = PaymentStatuses.Refunded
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
			var no = request.RmaId ?? request.ReturnRequestId.ToString();
			// 依 SKU 順序鎖，和取消訂單一樣，兩邊同時進行時才不會互等
			foreach (var (row, qty) in restock.OrderBy(r => r.Row.SkuId))
			{
				await _stock.ReturnAsync(row.OrderItemId, row.SkuId, qty, userId, $"退貨申請 {no}", ct);
				_logger.LogInformation("退貨申請 {ReturnRequestId} 加回庫存：SKU {SkuId} 共 {Qty} 件，處理人 {UserId}", request.ReturnRequestId, row.SkuId, qty, userId);
			}
			return restock.Sum(r => r.Qty);
		}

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
