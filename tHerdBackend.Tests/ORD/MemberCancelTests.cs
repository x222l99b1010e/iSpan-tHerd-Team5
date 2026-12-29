using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.ORD;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.ORD
{
	/// <summary>會員取消自己還沒付款的訂單</summary>
	[Collection(DatabaseCollection.Name)]
	public class MemberCancelTests(TestDatabase database)
	{
		private const int Stock = 10;

		private readonly TestData _data = new(database);

		[Theory]
		[InlineData(PaymentStatuses.Pending)]
		[InlineData(PaymentStatuses.Failed)]
		public async Task 取消會加回庫存並退還優惠券(string payment)
		{
			var member = await _data.MemberAsync();
			var sku = await _data.StockedSkuAsync(qty: Stock);
			var coupon = await _data.OwnedCouponAsync(member);
			var order = await _data.OrderAsync(member, (sku.SkuId, 3), coupon.CouponCode, o => o.PaymentStatus = payment);
			Assert.True(await CanCancelAsync(order));

			Assert.Equal("這張訂單不用再付款了\n優惠券已退還", await CancelAsync(order));

			Assert.Equal(OrderStatuses.Cancelled, (await _data.FindOrderAsync(order.OrderId)).OrderStatusId);
			Assert.Equal(Stock, (await _data.StockOfAsync(sku.SkuId)).Total);
			Assert.Equal(WalletCoupons.Unused, Assert.Single(await _data.WalletAsync(coupon.CouponId)).Status);
			await using var scope = database.NewScope();
			Assert.True(await scope.Db.SupStockHistories.AnyAsync(h => h.Reviser == member && h.Remark == "會員取消訂單 " + order.OrderNo));
		}

		[Theory]
		[InlineData(PaymentStatuses.Auth, ShippingStatuses.Unshipped, OrderStatuses.Pending)]
		[InlineData(PaymentStatuses.Paid, ShippingStatuses.Unshipped, OrderStatuses.Pending)]
		[InlineData(PaymentStatuses.Refunding, ShippingStatuses.Unshipped, OrderStatuses.Pending)]
		[InlineData(PaymentStatuses.Pending, ShippingStatuses.Shipped, OrderStatuses.Confirmed)]
		[InlineData(PaymentStatuses.Pending, ShippingStatuses.Unshipped, OrderStatuses.Cancelled)]
		public async Task 已經付款出貨或取消的不能取消(string payment, string shipping, string status)
		{
			var order = await OrderAsync(o => (o.PaymentStatus, o.ShippingStatusId, o.OrderStatusId) = (payment, shipping, status));
			Assert.False(await CanCancelAsync(order));

			await Assert.ThrowsAsync<UserFacingException>(() => CancelAsync(order));

			await UnchangedAsync(order);
		}

		[Fact]
		public async Task 別人的或看不到的訂單不能取消也不會去問綠界()
		{
			var order = await OrderAsync();
			var hidden = await OrderAsync(o => o.IsVisibleToMember = false);
			string? Never(string _) => throw new InvalidOperationException("不應該問綠界");

			foreach (var (target, member) in new[] { (order, await _data.MemberAsync()), (hidden, hidden.UserNumberId) })
			{
				await using var scope = database.NewScope();
				var error = await Assert.ThrowsAsync<UserFacingException>(() => FakeEcpay.OrdersWith(scope, Never).CancelUnpaidAsync(target.OrderId, member));
				Assert.Contains("找不到這張訂單", error.Message);
				await UnchangedAsync(target);
			}
		}

		[Fact]
		public async Task 綠界說已經付款時改成已付款不取消()
		{
			var order = await OrderAsync();

			var error = await Assert.ThrowsAsync<UserFacingException>(() => CancelAsync(order, FakeEcpay.Paid));

			Assert.Contains("已經收到款項", error.Message);
			var saved = await _data.FindOrderAsync(order.OrderId);
			Assert.Equal((OrderStatuses.Pending, PaymentStatuses.Paid), (saved.OrderStatusId, saved.PaymentStatus));
		}

		[Fact]
		public async Task 問不到綠界時先不取消()
		{
			var order = await OrderAsync();

			var error = await Assert.ThrowsAsync<UserFacingException>(() => CancelAsync(order, null));

			Assert.Contains("過幾分鐘再試", error.Message);
			await UnchangedAsync(order);
		}

		[Fact]
		public async Task 收過金額不對的款項時不能取消()
		{
			var order = await OrderAsync();
			await using (var scope = database.NewScope())
			{
				scope.Db.OrdEcpayReturnNotifications.Add(new OrdEcpayReturnNotification
				{
					ReceivedDate = TaiwanTime.Now, MerchantTradeNo = order.OrderNo, TradeNo = "TEST", RtnCode = 1, RtnMsg = "交易成功",
					TradeAmt = 1, PaymentType = "Credit", TradeDate = TaiwanTime.Now, CheckMacValue = ""
				});
				await scope.Db.SaveChangesAsync();
			}

			await Assert.ThrowsAsync<UserFacingException>(() => CancelAsync(order));

			await UnchangedAsync(order);
		}

		[Fact]
		public async Task 同時按好幾次只取消一次()
		{
			var order = await OrderAsync();

			var succeeded = await Concurrently.RunAsync(database, 4, (scope, _) => OrdersAnswering(scope, order, FakeEcpay.Unpaid).CancelUnpaidAsync(order.OrderId, order.UserNumberId));

			Assert.Equal(1, succeeded);
			Assert.Equal(Stock, await StockAsync(order));
		}

		[Fact]
		public async Task 取消和付款通知同時到時不會漏掉款項()
		{
			for (var round = 0; round < 10; round++)
			{
				var order = await OrderAsync();
				await Concurrently.RunAsync(database, 2, (scope, i) => i == 0
					? OrdersAnswering(scope, order, FakeEcpay.Unpaid).CancelUnpaidAsync(order.OrderId, order.UserNumberId)
					: scope.Get<IOrderPaymentService>().HandleNotificationAsync(PaidNotice(order)));

				var saved = await _data.FindOrderAsync(order.OrderId);
				var cancelled = saved.OrderStatusId == OrderStatuses.Cancelled;
				Assert.Equal(cancelled ? PaymentStatuses.Refunding : PaymentStatuses.Paid, saved.PaymentStatus);
				Assert.Equal(cancelled ? 1 : 0, await TicketsAsync(order));
			}
		}

		[Fact]
		public async Task 一邊取消一邊用優惠券買同一項商品不會互相卡住()
		{
			for (var round = 0; round < 10; round++)
			{
				var member = await _data.MemberAsync();
				var sku = await _data.StockedSkuAsync(qty: Stock);
				var (used, unused) = (await _data.OwnedCouponAsync(member), await _data.OwnedCouponAsync(member));
				var order = await _data.OrderAsync(member, (sku.SkuId, 2), used.CouponCode);
				var draft = await _data.DraftAsync(member, unused.CouponCode, null, (sku.SkuId, 1));

				var succeeded = await Concurrently.RunAsync(database, 2, (scope, i) => i == 0
					? OrdersAnswering(scope, order, FakeEcpay.Unpaid).CancelUnpaidAsync(order.OrderId, member)
					: scope.Get<OrderPlacer>().PlaceAsync(draft));

				Assert.Equal(2, succeeded);
				Assert.Equal(Stock - 1, (await _data.StockOfAsync(sku.SkuId)).Total);
			}
		}

		[Fact]
		public async Task 取消後不能再開付款頁()
		{
			var order = await OrderAsync();
			await CancelAsync(order);

			await using var scope = database.NewScope();
			var error = await Assert.ThrowsAsync<UserFacingException>(() => scope.Get<IOrderPaymentService>().CreateFormAsync(order.OrderNo, order.UserNumberId));

			Assert.Contains("已經取消", error.Message);
		}

		[Fact]
		public async Task 取消後才付款又漏接通知時會開一張退款工單()
		{
			var order = await OrderAsync();
			await CancelAsync(order);

			for (var i = 0; i < 2; i++)
			{
				await using var scope = database.NewScope();
				await FakeEcpay.OrdersWith(scope, tradeNo => FakeEcpay.Answer(order, tradeNo, tradeNo == order.OrderNo ? FakeEcpay.Paid : FakeEcpay.Unpaid)).RecheckCancelledAsync();
			}

			var saved = await _data.FindOrderAsync(order.OrderId);
			Assert.Equal((OrderStatuses.Cancelled, PaymentStatuses.Refunding), (saved.OrderStatusId, saved.PaymentStatus));
			Assert.Equal(1, await TicketsAsync(order));
		}

		private async Task<OrdOrder> OrderAsync(Action<OrdOrder>? change = null)
		{
			var sku = await _data.StockedSkuAsync(qty: Stock);
			return await _data.OrderAsync(await _data.MemberAsync(), (sku.SkuId, 3), change: change);
		}

		private static OrderAdminService OrdersAnswering(TestScope scope, OrdOrder order, string? status)
			=> FakeEcpay.OrdersWith(scope, tradeNo => status == null ? null : FakeEcpay.Answer(order, tradeNo, status));

		/// <summary>會員取消，綠界回答 status；null 是連不上</summary>
		private async Task<string> CancelAsync(OrdOrder order, string? status = FakeEcpay.Unpaid)
		{
			await using var scope = database.NewScope();
			return await OrdersAnswering(scope, order, status).CancelUnpaidAsync(order.OrderId, order.UserNumberId);
		}

		private async Task<bool> CanCancelAsync(OrdOrder order)
		{
			await using var scope = database.NewScope();
			return (await scope.Get<IMemberOrderService>().GetOrderAsync(order.UserNumberId, order.OrderId)).CanCancel;
		}

		private async Task UnchangedAsync(OrdOrder order)
		{
			var saved = await _data.FindOrderAsync(order.OrderId);
			Assert.Equal((order.OrderStatusId, order.PaymentStatus), (saved.OrderStatusId, saved.PaymentStatus));
			Assert.Equal(Stock - 3, await StockAsync(order));
		}

		private async Task<int> StockAsync(OrdOrder order)
		{
			await using var scope = database.NewScope();
			var sku = await scope.Db.OrdOrderItems.Where(i => i.OrderId == order.OrderId).Select(i => i.SkuId).SingleAsync();
			return (await _data.StockOfAsync(sku)).Total;
		}

		private async Task<int> TicketsAsync(OrdOrder order)
		{
			await using var scope = database.NewScope();
			return await scope.Db.CsTickets.CountAsync(t => t.UserId == order.UserNumberId);
		}

		private static Dictionary<string, string> PaidNotice(OrdOrder order)
		{
			var fields = new Dictionary<string, string>
			{
				["MerchantTradeNo"] = order.OrderNo,
				["TradeNo"] = $"T{order.OrderId}",
				["RtnCode"] = "1",
				["RtnMsg"] = "Succeeded",
				["TradeAmt"] = OrderPaymentService.AmountOf(order).ToString(System.Globalization.CultureInfo.InvariantCulture),
				["PaymentType"] = "Credit",
				["PaymentDate"] = "2026/01/01 12:00:00",
				["TradeDate"] = "2026/01/01 11:59:00",
				["SimulatePaid"] = "0"
			};
			fields["CheckMacValue"] = EcpaySignature.Of(fields);
			return fields;
		}
	}
}
