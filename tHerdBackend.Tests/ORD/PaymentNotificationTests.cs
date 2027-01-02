using Microsoft.EntityFrameworkCore;
using System.Globalization;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.ORD;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.ORD
{
	/// <summary>綠界通知付款結果之後，訂單變成什麼狀態</summary>
	[Collection(DatabaseCollection.Name)]
	public class PaymentNotificationTests(TestDatabase database)
	{
		private const string Received = "1|OK";
		private const int Succeeded = 1;
		private const int Declined = 10100248;

		private readonly TestData _data = new(database);

		[Fact]
		public async Task 付款成功會改成已付款()
		{
			var order = await OrderAsync();

			Assert.Equal(Received, await NotifyAsync(order));

			Assert.Equal(PaymentStatuses.Paid, await PaymentStatusOfAsync(order));
		}

		[Fact]
		public async Task 同一筆通知重送只記一次付款()
		{
			var order = await OrderAsync();

			await NotifyAsync(order);
			Assert.Equal(Received, await NotifyAsync(order));

			var change = Assert.Single(await _data.PaymentHistoryAsync(order.OrderId));
			Assert.Equal((PaymentStatuses.Pending, PaymentStatuses.Paid, AuditInfoDto.SystemUserId), (change.FromStatus, change.ToStatus, change.Creator));
			await using var scope = database.NewScope();
			Assert.Equal(1, await scope.Db.OrdPayments.CountAsync(p => p.OrderId == order.OrderId));
			Assert.False(await scope.Db.CsTickets.AnyAsync(t => t.UserId == order.UserNumberId));
		}

		[Fact]
		public async Task 付款失敗後換新的交易編號可以再付一次()
		{
			var order = await OrderAsync();

			await NotifyAsync(order, fields => fields["RtnCode"] = Declined.ToString(CultureInfo.InvariantCulture));
			Assert.Equal(PaymentStatuses.Pending, await PaymentStatusOfAsync(order));

			await NotifyAsync(order, fields => (fields["MerchantTradeNo"], fields["TradeNo"]) = (OrderNumbers.RetryTradeNo(order.OrderNo), $"T{order.OrderId}R"));
			Assert.Equal(PaymentStatuses.Paid, await PaymentStatusOfAsync(order));
		}

		[Fact]
		public async Task 檢查碼不對的通知不處理()
		{
			var order = await OrderAsync();

			var reply = await NotifyAsync(order, tamper: fields => fields["CheckMacValue"] = new string('0', 64));

			Assert.NotEqual(Received, reply);
			Assert.Equal(PaymentStatuses.Pending, await PaymentStatusOfAsync(order));
		}

		[Fact]
		public async Task 簽章之後被改過的通知不處理()
		{
			var order = await OrderAsync();

			var reply = await NotifyAsync(order,
				change: fields => fields["RtnCode"] = Declined.ToString(CultureInfo.InvariantCulture),
				tamper: fields => fields["RtnCode"] = Succeeded.ToString(CultureInfo.InvariantCulture));

			Assert.NotEqual(Received, reply);
			Assert.Equal(PaymentStatuses.Pending, await PaymentStatusOfAsync(order));
		}

		[Fact]
		public async Task 金額不對時不會改成已付款()
		{
			var order = await OrderAsync();

			Assert.NotEqual(Received, await NotifyAsync(order, fields => fields["TradeAmt"] = "1"));

			Assert.Equal(PaymentStatuses.Pending, await PaymentStatusOfAsync(order));
		}

		[Fact]
		public async Task 模擬付款不會改成已付款()
		{
			var order = await OrderAsync();

			await NotifyAsync(order, fields => fields["SimulatePaid"] = "1");

			Assert.Equal(PaymentStatuses.Pending, await PaymentStatusOfAsync(order));
		}

		[Fact]
		public async Task 取消後才收到款項會改成退款中並開工單()
		{
			var order = await OrderAsync(o => o.OrderStatusId = OrderStatuses.Cancelled);

			Assert.Equal(Received, await NotifyAsync(order));

			Assert.Equal(PaymentStatuses.Refunding, await PaymentStatusOfAsync(order));
			Assert.Contains("訂單取消後收到款項", Assert.Single(await _data.PaymentHistoryAsync(order.OrderId)).Reason);
			await using var scope = database.NewScope();
			Assert.Contains(order.OrderNo, (await scope.Db.CsTickets.SingleAsync(t => t.UserId == order.UserNumberId)).Subject);
		}

		[Fact]
		public async Task 人工改成已付款後才收到通知時不開退款工單()
		{
			var order = await OrderAsync(o => o.PaymentStatus = PaymentStatuses.Paid);

			Assert.Equal(Received, await NotifyAsync(order));

			Assert.Equal(PaymentStatuses.Paid, await PaymentStatusOfAsync(order));
			Assert.Contains("人工改成已付款", Assert.Single(await _data.PaymentHistoryAsync(order.OrderId)).Reason);
			Assert.Equal(0, await TicketCountAsync(order));
		}

		[Theory]
		[InlineData(ReceivedVia.MissedNotice, 0, 1)]
		[InlineData(ReceivedVia.Other, 1, 2)]
		public async Task 員工改成已付款後才收到通知時照當初選的收款方式處理(ReceivedVia via, int tickets, int receipts)
		{
			var order = await OrderAsync();
			await using var scope = database.NewScope();
			var orders = scope.Get<IOrderAdminService>();
			await orders.ChangeStatusAsync(new OrderStatusChangeDto
			{
				OrderId = order.OrderId, Field = OrderStatusField.Payment, From = PaymentStatuses.Pending, To = PaymentStatuses.Paid, Reason = "測試", ReceivedVia = via
			}, TestData.StaffId);

			Assert.Equal(Received, await NotifyAsync(order));
			Assert.Equal(Received, await NotifyAsync(order));

			Assert.Equal(PaymentStatuses.Paid, await PaymentStatusOfAsync(order));
			Assert.Equal(tickets, await TicketCountAsync(order));
			Assert.Equal(receipts, Assert.Single(await orders.GetDetailsAsync([order.OrderId])).Receipts.Count);
		}

		[Theory]
		[InlineData(PaymentStatuses.Refunding, OrderStatuses.Pending)]
		[InlineData(PaymentStatuses.Refunded, OrderStatuses.Pending)]
		[InlineData(PaymentStatuses.Paid, OrderStatuses.Cancelled)]
		[InlineData(PaymentStatuses.Refunded, OrderStatuses.Cancelled)]
		public async Task 人工改成已付款又退款或取消後才收到通知時不會再退一次(string payment, string status)
		{
			var order = await OrderAsync(o => (o.PaymentStatus, o.OrderStatusId) = (payment, status));

			Assert.Equal(Received, await NotifyAsync(order));

			Assert.Equal(payment, await PaymentStatusOfAsync(order));
			Assert.Contains("付款狀態不變", Assert.Single(await _data.PaymentHistoryAsync(order.OrderId)).Reason);
			Assert.Equal(0, await TicketCountAsync(order));
		}

		[Fact]
		public async Task 同一張訂單付了兩次會開退款工單()
		{
			var order = await OrderAsync();

			await NotifyAsync(order);
			await NotifyAsync(order, fields => (fields["MerchantTradeNo"], fields["TradeNo"]) = (OrderNumbers.RetryTradeNo(order.OrderNo), $"T{order.OrderId}R"));

			Assert.Equal(PaymentStatuses.Paid, await PaymentStatusOfAsync(order));
			Assert.Equal(1, await TicketCountAsync(order));
		}

		[Fact]
		public async Task 人工改成已付款後收到兩筆款項會開一張退款工單()
		{
			var order = await OrderAsync(o => o.PaymentStatus = PaymentStatuses.Paid);

			await NotifyAsync(order);
			await NotifyAsync(order, fields => (fields["MerchantTradeNo"], fields["TradeNo"]) = (OrderNumbers.RetryTradeNo(order.OrderNo), $"T{order.OrderId}R"));

			Assert.Equal(1, await TicketCountAsync(order));
		}

		private async Task<int> TicketCountAsync(OrdOrder order)
		{
			await using var scope = database.NewScope();
			return await scope.Db.CsTickets.CountAsync(t => t.UserId == order.UserNumberId);
		}

		private async Task<OrdOrder> OrderAsync(Action<OrdOrder>? change = null)
		{
			var sku = await _data.StockedSkuAsync();
			return await _data.OrderAsync(await _data.MemberAsync(), (sku.SkuId, 1), change: change);
		}

		private async Task<string> PaymentStatusOfAsync(OrdOrder order) => (await _data.FindOrderAsync(order.OrderId)).PaymentStatus;

		/// <summary>送出付款成功的通知。change 在簽章之前改內容，tamper 在簽章之後改</summary>
		private async Task<string> NotifyAsync(OrdOrder order, Action<Dictionary<string, string>>? change = null, Action<Dictionary<string, string>>? tamper = null)
		{
			var fields = new Dictionary<string, string>
			{
				["MerchantTradeNo"] = order.OrderNo,
				["TradeNo"] = $"T{order.OrderId}",
				["RtnCode"] = Succeeded.ToString(CultureInfo.InvariantCulture),
				["RtnMsg"] = "Succeeded",
				["TradeAmt"] = OrderPaymentService.AmountOf(order).ToString(CultureInfo.InvariantCulture),
				["PaymentType"] = "Credit",
				["PaymentDate"] = "2026/01/01 12:00:00",
				["TradeDate"] = "2026/01/01 11:59:00",
				["SimulatePaid"] = "0"
			};
			change?.Invoke(fields);
			fields["CheckMacValue"] = EcpaySignature.Of(fields);
			tamper?.Invoke(fields);

			await using var scope = database.NewScope();
			return await scope.Get<IOrderPaymentService>().HandleNotificationAsync(fields);
		}
	}
}
