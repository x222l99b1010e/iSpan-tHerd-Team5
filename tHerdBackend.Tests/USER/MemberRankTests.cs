using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.USER;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.USER
{
	/// <summary>訂單完成、退款與到期時，會員等級跟著變</summary>
	[Collection(DatabaseCollection.Name)]
	public class MemberRankTests(TestDatabase database)
	{
		private const string Basic = "MR001", Silver = "MR002", Gold = "MR003";

		private static readonly int Year = TaiwanTime.Today.Year;

		private readonly TestData _data = new(database);

		[Fact]
		public async Task 訂單完成後消費滿升級金額就升級()
		{
			var member = await _data.MemberAsync();

			var small = await CompleteAsync(await DeliveredOrderAsync(member, 900));
			Assert.DoesNotContain("會員等級", small);
			Assert.Equal((Basic, null), await StandingAsync(member));

			var large = await CompleteAsync(await DeliveredOrderAsync(member, 2100));
			Assert.Contains($"會員等級升為「{Silver}」，有效到 {Year + 1}/12/31", large);
			Assert.Equal((Silver, YearEnd(Year + 1)), await StandingAsync(member));

			var history = Assert.Single(await HistoryAsync(member));
			Assert.Equal((Basic, Silver, RankChangeReasons.Upgrade, 3000m), (history.From, history.To, history.Reason, history.Amount));
		}

		[Fact]
		public async Task 運費和折扣不算在消費裡()
		{
			var member = await _data.MemberAsync();
			var coupon = await _data.OwnedCouponAsync(member);

			await CompleteAsync(await DeliveredOrderAsync(member, 3050, coupon.CouponCode));

			Assert.Equal(2950, await SpentAsync(member));
		}

		[Fact]
		public async Task 批次完成訂單也會升級()
		{
			var (first, second) = (await _data.MemberAsync(), await _data.MemberAsync());
			var ids = new List<int> { (await DeliveredOrderAsync(second, 3000)).OrderId, (await DeliveredOrderAsync(first, 2000)).OrderId, (await DeliveredOrderAsync(first, 1000)).OrderId };

			await using (var scope = database.NewScope())
				await scope.Get<IOrderAdminService>().ChangeStatusAsync(new OrderBulkStatusDto { OrderIds = ids, Field = OrderStatusField.Order, To = OrderStatuses.Completed }, TestData.StaffId);

			Assert.Equal(Silver, (await StandingAsync(first)).Rank);
			Assert.Equal(Silver, (await StandingAsync(second)).Rank);
		}

		[Fact]
		public async Task 同一位會員的訂單同時完成或退款時每一筆都會算到()
		{
			const int count = 6;
			var member = await _data.MemberAsync();
			var refunded = await DeliveredOrderAsync(member, 1000, qty: 3);
			await CompleteAsync(refunded);
			var request = await RefundAsync(refunded.OrderId, ReturnCodes.ScopeItems, refundQty: 1);
			var orders = new List<int>();
			for (var i = 0; i < count; i++) orders.Add((await DeliveredOrderAsync(member, 500)).OrderId);

			var succeeded = await Concurrently.RunAsync(database, count + 1, async (scope, i) => _ = i < count
				? await scope.Get<IOrderAdminService>().ChangeStatusAsync(Completing(orders[i]), TestData.StaffId)
				: (await scope.Get<IReturnAdminService>().CompleteAsync(new ReturnCompleteDto { ReturnRequestId = request }, TestData.StaffId)).Message);

			Assert.Equal(count + 1, succeeded);
			Assert.Equal(5000, await SpentAsync(member));
			Assert.Equal(Silver, (await StandingAsync(member)).Rank);
		}

		[Fact]
		public async Task 訂單改回未完成會退回升級之前的等級()
		{
			var member = await _data.MemberAsync();
			var order = await DeliveredOrderAsync(member, 3000);
			await CompleteAsync(order);

			var message = await ChangeAsync(order.OrderId, OrderStatusField.Order, OrderStatuses.Completed, OrderStatuses.Processing);

			Assert.Contains($"會員等級改為「{Basic}」", message);
			Assert.Equal((Basic, null), await StandingAsync(member));
		}

		[Fact]
		public async Task 退貨處理中還是算消費而且完成日不會變()
		{
			var member = await _data.MemberAsync();
			var order = await DeliveredOrderAsync(member, 3000);
			await CompleteAsync(order);
			var completed = (await _data.FindOrderAsync(order.OrderId)).CompletedDate;

			await ChangeAsync(order.OrderId, OrderStatusField.Order, OrderStatuses.Completed, OrderStatuses.Returning);
			Assert.Equal(Silver, (await StandingAsync(member)).Rank);

			await ChangeAsync(order.OrderId, OrderStatusField.Order, OrderStatuses.Returning, OrderStatuses.Completed);
			Assert.Equal(completed, (await _data.FindOrderAsync(order.OrderId)).CompletedDate);
		}

		[Fact]
		public async Task 部分退款結案後扣掉退款金額()
		{
			var member = await _data.MemberAsync();
			var order = await DeliveredOrderAsync(member, 1000, qty: 3);
			await CompleteAsync(order);
			var request = await RefundAsync(order.OrderId, ReturnCodes.ScopeItems, refundQty: 1);

			Assert.Equal(Silver, (await StandingAsync(member)).Rank);
			var message = await CloseAsync(request);

			Assert.Contains("會員等級改為「MR006」", message);
			Assert.Equal(2000, await SpentAsync(member));
			Assert.Equal(("MR006", YearEnd(Year + 1)), await StandingAsync(member));
		}

		[Fact]
		public async Task 整筆退款結案後這張訂單不算消費()
		{
			var member = await _data.MemberAsync();
			var order = await DeliveredOrderAsync(member, 3000);
			await CompleteAsync(order);
			var request = await RefundAsync(order.OrderId, ReturnCodes.ScopeOrder, refundQty: 0);

			var message = await CloseAsync(request);

			Assert.Equal(PaymentStatuses.Refunded, (await _data.FindOrderAsync(order.OrderId)).PaymentStatus);
			Assert.Contains($"RMA{order.OrderId}", Assert.Single(await _data.PaymentHistoryAsync(order.OrderId)).Reason);
			Assert.Contains($"會員等級改為「{Basic}」", message);
			Assert.Equal((Basic, null), await StandingAsync(member));
		}

		[Fact]
		public async Task 到期後依去年的消費保級或降級()
		{
			var expired = YearEnd(Year - 1);
			var renewed = await _data.MemberAsync(m => (m.MemberRankId, m.MemberRankExpireDate) = (Gold, expired));
			var lowered = await _data.MemberAsync(m => (m.MemberRankId, m.MemberRankExpireDate) = (Gold, expired));
			var current = await _data.MemberAsync(m => (m.MemberRankId, m.MemberRankExpireDate) = (Gold, YearEnd(Year)));
			await CompletedLastYearAsync(renewed, 10000);
			await CompletedLastYearAsync(lowered, 9999);

			await using (var scope = database.NewScope()) await scope.Get<MemberRankService>().CheckExpiredAsync();

			Assert.Equal((Gold, YearEnd(Year)), await StandingAsync(renewed));
			Assert.Equal((Silver, YearEnd(Year)), await StandingAsync(lowered));
			Assert.Equal((Gold, YearEnd(Year)), await StandingAsync(current));
			Assert.Equal(RankChangeReasons.Renew, Assert.Single(await HistoryAsync(renewed)).Reason);
			Assert.Equal(RankChangeReasons.Downgrade, Assert.Single(await HistoryAsync(lowered)).Reason);
			Assert.Empty(await HistoryAsync(current));
		}

		[Fact]
		public async Task 好幾年沒有檢查會一年一年補算()
		{
			var member = await _data.MemberAsync(m => (m.MemberRankId, m.MemberRankExpireDate) = (Gold, YearEnd(Year - 2)));

			await using (var scope = database.NewScope()) await scope.Get<MemberRankService>().CheckExpiredAsync();

			Assert.Equal(("MR006", YearEnd(Year)), await StandingAsync(member));
			Assert.Equal(2, (await HistoryAsync(member)).Count);
		}

		private static DateOnly YearEnd(int year) => new(year, 12, 31);

		private static OrderStatusChangeDto Completing(int orderId) => new() { OrderId = orderId, Field = OrderStatusField.Order, From = OrderStatuses.Pending, To = OrderStatuses.Completed };

		private async Task<OrdOrder> DeliveredOrderAsync(int member, decimal price, string? couponCode = null, int qty = 1)
		{
			var sku = await _data.StockedSkuAsync(price);
			return await _data.OrderAsync(member, (sku.SkuId, qty), couponCode, o => (o.PaymentStatus, o.ShippingStatusId, o.DeliveredDate) = (PaymentStatuses.Paid, ShippingStatuses.Delivered, TaiwanTime.Now));
		}

		private async Task CompletedLastYearAsync(int member, decimal price)
		{
			var sku = await _data.StockedSkuAsync(price);
			await _data.OrderAsync(member, (sku.SkuId, 1), change: o => (o.PaymentStatus, o.ShippingStatusId, o.OrderStatusId, o.CompletedDate)
				= (PaymentStatuses.Paid, ShippingStatuses.Delivered, OrderStatuses.Completed, new DateTime(Year - 1, 6, 1)));
		}

		private Task<string> CompleteAsync(OrdOrder order) => ChangeAsync(order.OrderId, OrderStatusField.Order, OrderStatuses.Pending, OrderStatuses.Completed);

		private async Task<string> ChangeAsync(int orderId, OrderStatusField field, string from, string to)
		{
			await using var scope = database.NewScope();
			return await scope.Get<IOrderAdminService>().ChangeStatusAsync(new OrderStatusChangeDto { OrderId = orderId, Field = field, From = from, To = to }, TestData.StaffId);
		}

		/// <summary>已經核准、等著結案的退款申請</summary>
		private async Task<int> RefundAsync(int orderId, string scopeCode, int refundQty)
		{
			await using var scope = database.NewScope();
			var item = await scope.Db.OrdOrderItems.SingleAsync(i => i.OrderId == orderId);
			var request = new OrdReturnRequest
			{
				OrderId = orderId,
				RmaId = $"RMA{orderId}",
				RequestType = ReturnCodes.Refund,
				RefundScope = scopeCode,
				Status = ReturnStatuses.Refunding,
				ReasonCode = "other",
				CreatedDate = TaiwanTime.Now
			};
			if (refundQty > 0)
				request.OrdReturnItems.Add(new OrdReturnItem { OrderId = orderId, OrderItemId = item.OrderItemId, Qty = refundQty, ApprovedQty = refundQty, RefundQty = refundQty, RefundUnitAmount = item.UnitPrice, CreatedDate = TaiwanTime.Now });
			scope.Db.OrdReturnRequests.Add(request);
			await scope.Db.SaveChangesAsync();
			return request.ReturnRequestId;
		}

		private async Task<string> CloseAsync(int returnRequestId)
		{
			await using var scope = database.NewScope();
			var (message, errors) = await scope.Get<IReturnAdminService>().CompleteAsync(new ReturnCompleteDto { ReturnRequestId = returnRequestId }, TestData.StaffId);
			Assert.Empty(errors);
			return message;
		}

		private async Task<(string Rank, DateOnly? Until)> StandingAsync(int member)
		{
			await using var scope = database.NewScope();
			var user = await scope.Db.AspNetUsers.AsNoTracking().SingleAsync(u => u.UserNumberId == member);
			return (user.MemberRankId, user.MemberRankExpireDate);
		}

		private async Task<decimal> SpentAsync(int member)
		{
			await using var scope = database.NewScope();
			return (await scope.Get<MemberRankService>().GetMineAsync(member)).Spent;
		}

		private async Task<List<RankHistoryDto>> HistoryAsync(int member)
		{
			await using var scope = database.NewScope();
			return await scope.Get<MemberRankService>().GetHistoryAsync(member);
		}
	}
}
