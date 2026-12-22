using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.ORD
{
	public class ReturnAdminService : IReturnAdminService
	{
		private const string NotFound = "找不到這張申請，請重新整理";
		private const string LegacyPartial = "partial";
		private const string ScopeOrder = "order";

		private readonly tHerdDBContext _db;
		private readonly IOrderAdminService _orders;
		private OrderCodeBook? _codes;

		public ReturnAdminService(tHerdDBContext db, IOrderAdminService orders)
		{
			_db = db;
			_orders = orders;
		}

		private async Task<OrderCodeBook> CodesAsync(CancellationToken ct) => _codes ??= await OrderCodeBook.LoadAsync(_db, ct);

		// 舊資料的 full、partial 就是現在的 order、items
		private static bool IsWholeOrder(string scope)
			=> !OrderState.Is(scope, ReturnCodes.ScopeItems) && !OrderState.Is(scope, LegacyPartial);

		private static string ScopeText(OrderCodeBook codes, string scope)
			=> codes.Text(ReturnCodes.ScopeCodeId, IsWholeOrder(scope) ? ScopeOrder : ReturnCodes.ScopeItems);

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
						i.OrderItem.UnitPrice,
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
			// 代碼表沒有的原因代碼（前台送出的舊值）只顯示會員寫的文字
			var reason = codes.Find(ReturnCodes.ReasonCodeId, row.ReasonCode)?.Text;
			var reasonParts = new[] { reason, row.ReasonText?.Trim() }.Where(part => !string.IsNullOrEmpty(part)).Distinct();
			return new ReturnDetailsDto
			{
				ReturnRequestId = id,
				RmaId = row.RmaId,
				RequestType = row.RequestType.ToLowerInvariant(),
				TypeText = codes.Text(ReturnCodes.TypeCodeId, row.RequestType),
				ScopeText = ScopeText(codes, row.RefundScope),
				IsWholeOrder = IsWholeOrder(row.RefundScope),
				Status = row.Status.ToLowerInvariant(),
				StatusText = codes.Text(ReturnStatuses.CodeId, row.Status),
				ReasonText = string.Join("：", reasonParts) is { Length: > 0 } text ? text : "沒有填寫",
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
					RefundUnitAmount = i.RefundUnitAmount ?? RefundUnitAmount(i.UnitPrice, order.Subtotal, order.DiscountTotal)
				})
			};
		}

		/// <summary>退一件該退多少：訂單有折扣時按比例扣掉，四捨五入到元</summary>
		private static decimal RefundUnitAmount(decimal unitPrice, decimal subtotal, decimal discount)
		{
			var paidRate = subtotal > 0 ? 1 - Math.Clamp(discount / subtotal, 0, 1) : 1;
			return Math.Round(unitPrice * paidRate, 0, MidpointRounding.AwayFromZero);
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
			if (IsWholeOrder(request.RefundScope))
			{
				message = isRefund ? $"已核准整筆退款，訂單實付 {(order.Subtotal - order.DiscountTotal + order.ShippingFee).ToMoney()}" : "已核准整筆補寄";
			}
			else
			{
				var items = await _db.OrdReturnItems.Include(i => i.OrderItem).Where(i => i.ReturnRequestId == request.ReturnRequestId).ToListAsync(ct);
				errors.AddRange(await CheckItemsAsync(items, form, ct));
				if (errors.Count > 0) return ("", errors);

				decimal amount = 0;
				foreach (var item in items)
				{
					item.ApprovedQty = form.Items.First(i => i.RmaItemId == item.RmaItemId).ApprovedQty!.Value;
					item.RefundQty = isRefund ? item.ApprovedQty : 0;
					item.ReshipQty = isRefund ? 0 : item.ApprovedQty;
					item.RefundUnitAmount = isRefund ? RefundUnitAmount(item.OrderItem.UnitPrice, order.Subtotal, order.DiscountTotal) : null;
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

		public Task<string> CompleteAsync(int id, int userId, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				var request = await LockAsync(id, ct);
				var isRefund = OrderState.Is(request.Status, ReturnStatuses.Refunding);
				if (!isRefund && !OrderState.Is(request.Status, ReturnStatuses.Reshipping)) throw await AlreadyHandledAsync(request, ct);

				request.Status = ReturnStatuses.Done;
				request.RevisedDate = TaiwanTime.Now;
				await _db.SaveChangesAsync(ct);

				// 整筆退款才能確定訂單的款項全部退了；只退部分品項時，付款狀態維持已付款
				if (!isRefund || !IsWholeOrder(request.RefundScope)) return "已結案";
				var payment = await _db.OrdOrders.Where(o => o.OrderId == request.OrderId).Select(o => o.PaymentStatus).FirstAsync(ct);
				if (!OrderState.Is(payment, PaymentStatuses.Paid) && !OrderState.Is(payment, PaymentStatuses.Refunding)) return "已結案";
				await _orders.ChangeStatusAsync(new OrderStatusChangeDto
				{
					OrderId = request.OrderId,
					Field = OrderStatusField.Payment,
					From = payment,
					To = PaymentStatuses.Refunded
				}, userId, ct);
				return "已結案，訂單付款狀態改成已退款";
			}, ct);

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
