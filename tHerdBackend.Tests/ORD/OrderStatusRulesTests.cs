using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Services.ORD;

namespace tHerdBackend.Tests.ORD
{
	/// <summary>每一種狀態下，還能改成哪些狀態</summary>
	public class OrderStatusRulesTests
	{
		[Theory]
		[InlineData("pending", "pending", "auth paid failed")]
		[InlineData("failed", "pending", "pending auth paid")]
		[InlineData("paid", "confirmed", "refunding refunded")]
		[InlineData("refunding", "cancelled", "paid refunded")]
		[InlineData("refunded", "cancelled", "")]
		[InlineData("pending", "cancelled", "auth failed")]
		public void 付款狀態(string payment, string order, string allowed)
			=> AssertAllowed(new OrderState(payment, ShippingStatuses.Unshipped, order), OrderStatusField.Payment, PaymentStatuses.All, allowed);

		[Theory]
		[InlineData("pending", "unshipped", "pending", "pending picking packed")]
		[InlineData("paid", "unshipped", "confirmed", "pending picking packed shipped")]
		[InlineData("refunding", "packed", "confirmed", "unshipped pending picking")]
		[InlineData("paid", "shipped", "processing", "unshipped pending picking packed shipping delivered returned")]
		[InlineData("paid", "delivered", "processing", "shipped shipping returned")]
		[InlineData("paid", "delivered", "completed", "returned")]
		[InlineData("paid", "returned", "rmaing", "")]
		[InlineData("paid", "unshipped", "cancelled", "")]
		public void 配送狀態(string payment, string shipping, string order, string allowed)
			=> AssertAllowed(new OrderState(payment, shipping, order), OrderStatusField.Shipping, ShippingStatuses.All, allowed);

		[Theory]
		[InlineData("pending", "unshipped", "pending", "confirmed processing cancelled")]
		[InlineData("paid", "packed", "confirmed", "pending processing cancelled")]
		[InlineData("paid", "shipped", "processing", "pending confirmed rmaing")]
		[InlineData("paid", "delivered", "processing", "pending confirmed completed rmaing")]
		[InlineData("refunded", "delivered", "rmaing", "pending confirmed processing")]
		[InlineData("paid", "returned", "rmaing", "pending confirmed processing cancelled")]
		[InlineData("paid", "unshipped", "cancelled", "")]
		public void 訂單狀態(string payment, string shipping, string order, string allowed)
			=> AssertAllowed(new OrderState(payment, shipping, order), OrderStatusField.Order, OrderStatuses.All, allowed);

		[Fact]
		public void 舊資料的狀態代碼有大寫也判斷得出來()
			=> AssertAllowed(new OrderState("Paid", "Unshipped", "Pending"), OrderStatusField.Shipping, ShippingStatuses.All, "pending picking packed shipped");

		[Theory]
		[InlineData("pending", "pending", true)]
		[InlineData("failed", "confirmed", true)]
		[InlineData("pending", "cancelled", false)]
		[InlineData("auth", "pending", false)]
		[InlineData("paid", "pending", false)]
		[InlineData("refunded", "cancelled", false)]
		public void 會員能不能付款(string payment, string order, bool canPay)
			=> Assert.Equal(canPay, OrderStatusRules.CanPay(payment, order));

		private static void AssertAllowed(OrderState now, OrderStatusField field, string[] codes, string allowed)
			=> Assert.Equal(allowed, string.Join(' ', OrderStatusRules.Allowed(now, field, codes)));
	}
}
