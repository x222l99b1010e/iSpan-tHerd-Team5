using System.Globalization;
using System.Web;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.ORD;
using tHerdBackend.Services.USER;

namespace tHerdBackend.Tests.Support
{
	/// <summary>假的綠界，回答訂單有沒有付款</summary>
	public static class FakeEcpay
	{
		public const string Unpaid = "0";
		public const string Paid = "1";

		/// <summary>會問假綠界的訂單服務。answer 收到交易編號，回傳回應的內容，null 是連不上</summary>
		public static OrderAdminService OrdersWith(TestScope scope, Func<string, string?> answer)
		{
			var config = new ECPayConfigDTO { MerchantID = "test", PaymentUrl = "https://ecpay.test/Cashier/AioCheckOut/V5" };
			(config.HashKey, config.HashIV) = (EcpaySignature.HashKey, EcpaySignature.HashIv);
			var http = new FakeHttp(async request =>
			{
				Assert.Equal("/Cashier/QueryTradeInfo/V5", request.RequestUri!.AbsolutePath);
				var form = await request.Content!.ReadAsStringAsync();
				return answer(HttpUtility.ParseQueryString(form)["MerchantTradeNo"]!);
			});
			var ecpay = new ECPayService(new HttpClient(http), Options.Create(config), NullLogger<ECPayService>.Instance);
			var payments = new OrderPaymentService(scope.Db, ecpay, NullLogger<OrderPaymentService>.Instance);
			return new OrderAdminService(scope.Db, scope.Get<IStockService>(), scope.Get<MemberRankService>(), payments,
				scope.Get<IOptions<OrderSettings>>(), NullLogger<OrderAdminService>.Instance);
		}

		/// <summary>綠界查詢交易的回應，檢查碼是對的</summary>
		public static string Answer(OrdOrder order, string tradeNo, string status)
		{
			var fields = new Dictionary<string, string>
			{
				["MerchantID"] = "test",
				["MerchantTradeNo"] = tradeNo,
				["TradeNo"] = $"Q{order.OrderId}{tradeNo.Length}",
				["TradeAmt"] = OrderPaymentService.AmountOf(order).ToString(CultureInfo.InvariantCulture),
				["PaymentDate"] = status == Paid ? "2026/12/01 10:20:30" : "",
				["PaymentType"] = "Credit",
				["TradeDate"] = "2026/12/01 10:15:00",
				["TradeStatus"] = status
			};
			fields["CheckMacValue"] = EcpaySignature.Of(fields);
			return string.Join('&', fields.Select(f => $"{f.Key}={f.Value}"));
		}
	}
}
