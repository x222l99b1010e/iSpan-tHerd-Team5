using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.ORD
{
	/// <summary>會員看到的訂單</summary>
	[Collection(DatabaseCollection.Name)]
	public class MemberOrderTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Theory]
		[InlineData(0, null)]
		[InlineData(8, "已經過了")]
		[InlineData(null, "沒有送達日期")]
		public async Task 已送達的訂單說明能不能申請退換貨(int? deliveredDaysAgo, string? reason)
		{
			var member = await _data.MemberAsync();
			var sku = await _data.StockedSkuAsync();
			await _data.OrderAsync(member, (sku.SkuId, 1), change: o =>
				(o.PaymentStatus, o.OrderStatusId, o.ShippingStatusId, o.DeliveredDate) =
					(PaymentStatuses.Paid, OrderStatuses.Completed, ShippingStatuses.Delivered, deliveredDaysAgo is { } days ? TaiwanTime.Today.AddDays(-days) : null));

			await using var scope = database.NewScope();
			var order = Assert.Single((await scope.Get<IMemberOrderService>().GetOrdersAsync(member, 1)).Items);

			Assert.Equal(reason == null, order.CanReturn);
			if (reason == null) Assert.Null(order.WhyNoReturn);
			else Assert.Contains(reason, order.WhyNoReturn);
		}

		[Fact]
		public async Task 不想要了只能退款不能補寄()
		{
			var member = await _data.MemberAsync();
			var sku = await _data.StockedSkuAsync();
			var order = await _data.OrderAsync(member, (sku.SkuId, 1), change: o =>
				(o.PaymentStatus, o.OrderStatusId, o.ShippingStatusId, o.DeliveredDate) = (PaymentStatuses.Paid, OrderStatuses.Completed, ShippingStatuses.Delivered, TaiwanTime.Today));
			await using var scope = database.NewScope();
			var orders = scope.Get<IMemberOrderService>();

			var reasons = (await orders.GetReturnFormAsync(member, order.OrderId)).Reasons;
			Assert.Equal(ReturnCodes.Unwanted, Assert.Single(reasons, r => r.RefundOnly).Value);

			Task<string> ApplyAsync(string type) => orders.CreateReturnAsync(member, new ReturnCreateDto { OrderId = order.OrderId, Type = type, ReasonCode = ReturnCodes.Unwanted, Scope = ReturnCodes.ScopeOrder });
			Assert.Contains("不能補寄", (await Assert.ThrowsAsync<UserFacingException>(() => ApplyAsync(ReturnCodes.Reship))).Message);
			Assert.NotEmpty(await ApplyAsync(ReturnCodes.Refund));
		}
	}
}
