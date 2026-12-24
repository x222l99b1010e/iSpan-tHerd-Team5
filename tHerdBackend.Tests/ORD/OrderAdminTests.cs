using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.ORD
{
	/// <summary>後台修改訂單狀態，以及跟著變的出貨單號、日期、庫存與優惠券</summary>
	[Collection(DatabaseCollection.Name)]
	public class OrderAdminTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Fact]
		public async Task 從出貨到完成會記下出貨單號與日期()
		{
			var order = await PaidOrderAsync();

			await ChangeAsync(order.OrderId, OrderStatusField.Shipping, ShippingStatuses.Unshipped, ShippingStatuses.Shipped);
			Assert.NotNull((await _data.FindOrderAsync(order.OrderId)).TrackingNumber);

			await ChangeAsync(order.OrderId, OrderStatusField.Shipping, ShippingStatuses.Shipped, ShippingStatuses.Delivered);
			await ChangeAsync(order.OrderId, OrderStatusField.Order, OrderStatuses.Pending, OrderStatuses.Completed);

			var saved = await _data.FindOrderAsync(order.OrderId);
			Assert.NotNull(saved.DeliveredDate);
			Assert.NotNull(saved.CompletedDate);
		}

		[Fact]
		public async Task 改回出貨前會清掉出貨單號()
		{
			var order = await PaidOrderAsync();
			await ChangeAsync(order.OrderId, OrderStatusField.Shipping, ShippingStatuses.Unshipped, ShippingStatuses.Shipped);

			await ChangeAsync(order.OrderId, OrderStatusField.Shipping, ShippingStatuses.Shipped, ShippingStatuses.Packed);

			Assert.Null((await _data.FindOrderAsync(order.OrderId)).TrackingNumber);
		}

		[Fact]
		public async Task 出貨前取消會把庫存加回原本的批號並退還優惠券()
		{
			var member = await _data.MemberAsync();
			var sku = await _data.SkuAsync();
			var early = await _data.StockInAsync(sku.SkuId, 2, expireInDays: 10);
			var late = await _data.StockInAsync(sku.SkuId, 5, expireInDays: 20);
			var coupon = await _data.OwnedCouponAsync(member);
			var order = await _data.OrderAsync(member, (sku.SkuId, 3), coupon.CouponCode);
			var sold = await _data.StockOfAsync(sku.SkuId);
			Assert.Equal((4, 0, 4), (sold.Total, sold[early], sold[late]));

			await ChangeAsync(order.OrderId, OrderStatusField.Order, OrderStatuses.Pending, OrderStatuses.Cancelled);

			var restored = await _data.StockOfAsync(sku.SkuId);
			Assert.Equal((7, 2, 5), (restored.Total, restored[early], restored[late]));
			var wallet = Assert.Single(await _data.WalletAsync(coupon.CouponId));
			Assert.Equal((WalletCoupons.Unused, null), (wallet.Status, wallet.UsedDate));
		}

		[Fact]
		public async Task 退回後取消不會加回庫存()
		{
			var order = await PaidOrderAsync(qty: 3, change: o => (o.ShippingStatusId, o.OrderStatusId) = (ShippingStatuses.Returned, OrderStatuses.Returning));
			var skuId = await SkuOfAsync(order);

			await ChangeAsync(order.OrderId, OrderStatusField.Order, OrderStatuses.Returning, OrderStatuses.Cancelled);

			Assert.Equal(7, (await _data.StockOfAsync(skuId)).Total);
		}

		[Fact]
		public async Task 畫面上的狀態已經過期時不能改()
		{
			var order = await PaidOrderAsync();
			await ChangeAsync(order.OrderId, OrderStatusField.Order, OrderStatuses.Pending, OrderStatuses.Confirmed);

			var error = await Assert.ThrowsAsync<UserFacingException>(
				() => ChangeAsync(order.OrderId, OrderStatusField.Order, OrderStatuses.Pending, OrderStatuses.Cancelled));

			Assert.Contains("請重新整理再處理", error.Message);
			Assert.Equal(OrderStatuses.Confirmed, (await _data.FindOrderAsync(order.OrderId)).OrderStatusId);
		}

		[Fact]
		public async Task 同時取消同一張訂單只會加回一次庫存()
		{
			var order = await PaidOrderAsync(qty: 3);
			var skuId = await SkuOfAsync(order);

			var succeeded = await Concurrently.RunAsync(database, 4, (scope, _) => scope.Get<IOrderAdminService>().ChangeStatusAsync(
				new OrderBulkStatusDto { OrderIds = [order.OrderId], Field = OrderStatusField.Order, To = OrderStatuses.Cancelled }, TestData.StaffId));

			// 批次修改不會丟例外，後面幾次是略過
			Assert.Equal(4, succeeded);
			Assert.Equal(10, (await _data.StockOfAsync(skuId)).Total);
		}

		[Fact]
		public async Task 批次修改會略過不能改的訂單()
		{
			var paid = await PaidOrderAsync();
			var unpaid = await PaidOrderAsync(change: o => o.PaymentStatus = PaymentStatuses.Pending);

			await using var scope = database.NewScope();
			var result = await scope.Get<IOrderAdminService>().ChangeStatusAsync(
				new OrderBulkStatusDto { OrderIds = [paid.OrderId, unpaid.OrderId], Field = OrderStatusField.Shipping, To = ShippingStatuses.Shipped }, TestData.StaffId);

			Assert.Equal(1, result.Updated);
			Assert.Contains(unpaid.OrderNo, Assert.Single(result.Skipped));
			Assert.Equal(ShippingStatuses.Shipped, (await _data.FindOrderAsync(paid.OrderId)).ShippingStatusId);
			Assert.Equal(ShippingStatuses.Unshipped, (await _data.FindOrderAsync(unpaid.OrderId)).ShippingStatusId);
		}

		[Theory]
		[InlineData(PaymentStatuses.Pending)]
		[InlineData(PaymentStatuses.Failed)]
		[InlineData(PaymentStatuses.Refunding)]
		public async Task 手動改成已付款要寫原因(string from)
		{
			var order = await PaidOrderAsync(change: o => o.PaymentStatus = from);

			var error = await Assert.ThrowsAsync<UserFacingException>(() => ChangeAsync(order.OrderId, OrderStatusField.Payment, from, PaymentStatuses.Paid, reason: "  "));
			Assert.Contains("請寫下原因", error.Message);
			Assert.Equal(from, (await _data.FindOrderAsync(order.OrderId)).PaymentStatus);
			Assert.Empty(await _data.PaymentHistoryAsync(order.OrderId));

			await ChangeAsync(order.OrderId, OrderStatusField.Payment, from, PaymentStatuses.Paid, reason: " 綠界後台查得到款項 ");
			Assert.Equal(PaymentStatuses.Paid, (await _data.FindOrderAsync(order.OrderId)).PaymentStatus);
			var row = Assert.Single(await _data.PaymentHistoryAsync(order.OrderId));
			Assert.Equal((from, PaymentStatuses.Paid, "綠界後台查得到款項", TestData.StaffId), (row.FromStatus, row.ToStatus, row.Reason, row.Creator));
		}

		[Fact]
		public async Task 其他付款狀態不用寫原因但會記下來()
		{
			var order = await PaidOrderAsync();

			await ChangeAsync(order.OrderId, OrderStatusField.Payment, PaymentStatuses.Paid, PaymentStatuses.Refunding);
			await ChangeAsync(order.OrderId, OrderStatusField.Payment, PaymentStatuses.Refunding, PaymentStatuses.Refunded);

			await using var scope = database.NewScope();
			var details = Assert.Single(await scope.Get<IOrderAdminService>().GetDetailsAsync([order.OrderId]));
			Assert.Equal([(PaymentStatuses.Paid, PaymentStatuses.Refunding, null), (PaymentStatuses.Refunding, PaymentStatuses.Refunded, null)],
				details.PaymentChanges.Select(c => (c.FromText, c.ToText, c.Reason)));
		}

		[Fact]
		public async Task 付款狀態不能批次修改()
		{
			var order = await PaidOrderAsync();
			await using var scope = database.NewScope();

			await Assert.ThrowsAsync<UserFacingException>(() => scope.Get<IOrderAdminService>().ChangeStatusAsync(
				new OrderBulkStatusDto { OrderIds = [order.OrderId], Field = OrderStatusField.Payment, To = PaymentStatuses.Refunded }, TestData.StaffId));
		}

		[Fact]
		public async Task 超過三天沒付款的訂單會自動取消()
		{
			var overdue = await PaidOrderAsync(qty: 3, change: o => (o.PaymentStatus, o.CreatedDate) = (PaymentStatuses.Pending, TaiwanTime.Now.AddDays(-4)));
			var recent = await PaidOrderAsync(change: o => (o.PaymentStatus, o.CreatedDate) = (PaymentStatuses.Pending, TaiwanTime.Now.AddDays(-2)));
			var paid = await PaidOrderAsync(change: o => o.CreatedDate = TaiwanTime.Now.AddDays(-4));

			await CancelOverdueAsync();

			Assert.Equal(OrderStatuses.Cancelled, (await _data.FindOrderAsync(overdue.OrderId)).OrderStatusId);
			Assert.Equal(10, (await _data.StockOfAsync(await SkuOfAsync(overdue))).Total);
			Assert.Equal(OrderStatuses.Pending, (await _data.FindOrderAsync(recent.OrderId)).OrderStatusId);
			Assert.Equal(OrderStatuses.Pending, (await _data.FindOrderAsync(paid.OrderId)).OrderStatusId);
		}

		[Fact]
		public async Task 已經收到款項的訂單不會自動取消()
		{
			var order = await PaidOrderAsync(change: o => (o.PaymentStatus, o.CreatedDate) = (PaymentStatuses.Pending, TaiwanTime.Now.AddDays(-4)));
			await using (var scope = database.NewScope())
			{
				// 金額對不上的通知：錢收到了，訂單仍是待付款
				scope.Db.OrdEcpayReturnNotifications.Add(new OrdEcpayReturnNotification
				{
					ReceivedDate = TaiwanTime.Now,
					MerchantTradeNo = order.OrderNo,
					TradeNo = "TEST",
					RtnCode = 1,
					RtnMsg = "交易成功",
					TradeAmt = 1,
					PaymentType = "Credit",
					TradeDate = TaiwanTime.Now,
					CheckMacValue = ""
				});
				await scope.Db.SaveChangesAsync();
			}

			await CancelOverdueAsync();

			Assert.Equal(OrderStatuses.Pending, (await _data.FindOrderAsync(order.OrderId)).OrderStatusId);
		}

		/// <summary>已付款、還沒出貨的訂單，商品原本有 10 件</summary>
		private async Task<OrdOrder> PaidOrderAsync(int qty = 1, Action<OrdOrder>? change = null)
		{
			var member = await _data.MemberAsync();
			var sku = await _data.StockedSkuAsync(qty: 10);
			return await _data.OrderAsync(member, (sku.SkuId, qty), change: order =>
			{
				order.PaymentStatus = PaymentStatuses.Paid;
				change?.Invoke(order);
			});
		}

		private async Task<int> SkuOfAsync(OrdOrder order)
		{
			await using var scope = database.NewScope();
			return scope.Db.OrdOrderItems.Single(i => i.OrderId == order.OrderId).SkuId;
		}

		private async Task ChangeAsync(int orderId, OrderStatusField field, string from, string to, string? reason = null)
		{
			await using var scope = database.NewScope();
			await scope.Get<IOrderAdminService>().ChangeStatusAsync(new OrderStatusChangeDto { OrderId = orderId, Field = field, From = from, To = to, Reason = reason }, TestData.StaffId);
		}

		private async Task CancelOverdueAsync()
		{
			await using var scope = database.NewScope();
			await scope.Get<IOrderAdminService>().CancelOverdueAsync();
		}
	}
}
