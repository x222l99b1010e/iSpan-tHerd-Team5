using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web;
using Microsoft.Extensions.Options;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Utilities;

namespace tHerdBackend.Services.ORD
{
	public class ECPayService : IECPayService
	{
		private const string CheckMacField = "CheckMacValue";

		private readonly ECPayConfigDTO _config;

		public ECPayService(IOptions<ECPayConfigDTO> config) => _config = config.Value;

		public string CreatePaymentForm(string tradeNo, int totalAmount, string itemName)
		{
			var fields = new Dictionary<string, string>
			{
				["MerchantID"] = _config.MerchantID,
				["MerchantTradeNo"] = tradeNo,
				["MerchantTradeDate"] = TaiwanTime.Now.ToString("yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture),
				["PaymentType"] = "aio",
				["TotalAmount"] = totalAmount.ToString(CultureInfo.InvariantCulture),
				["TradeDesc"] = "tHerd商城購物",
				["ItemName"] = itemName,
				// 設定檔的名稱和綠界相反：OrderResultUrl 是伺服器收付款結果的網址，ReturnUrl 是客人按「返回商店」的網址
				["ReturnURL"] = _config.OrderResultUrl,
				["ChoosePayment"] = "Credit",
				["EncryptType"] = "1",
				["ClientBackURL"] = _config.ReturnUrl
			};
			fields[CheckMacField] = CheckMac(fields);

			var html = new StringBuilder("<!DOCTYPE html><html><head><meta charset='utf-8'><title>跳轉中...</title></head><body>");
			html.Append("<h3>正在跳轉至綠界金流，請稍候...</h3>");
			html.Append($"<form id='ecpayForm' method='post' action='{WebUtility.HtmlEncode(_config.PaymentUrl)}'>");
			foreach (var (name, value) in fields)
				html.Append($"<input type='hidden' name='{name}' value='{WebUtility.HtmlEncode(value)}' />");
			html.Append("</form><script>document.getElementById('ecpayForm').submit();</script></body></html>");
			return html.ToString();
		}

		public bool IsAuthentic(IReadOnlyDictionary<string, string> fields)
			=> fields.TryGetValue(CheckMacField, out var received)
				&& CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(received), Encoding.UTF8.GetBytes(CheckMac(fields)));

		/// <summary>綠界規定的檢查碼：欄位依名稱排序，前後加上金鑰，網址編碼轉小寫後取 SHA256</summary>
		private string CheckMac(IEnumerable<KeyValuePair<string, string>> fields)
		{
			var sorted = fields.Where(f => f.Key != CheckMacField).OrderBy(f => f.Key, StringComparer.OrdinalIgnoreCase);
			var raw = $"HashKey={_config.HashKey}&{string.Join("&", sorted.Select(f => $"{f.Key}={f.Value}"))}&HashIV={_config.HashIV}";
			// 綠界用 .NET 的編碼方式，這幾個符號不編碼
			var encoded = HttpUtility.UrlEncode(raw).ToLowerInvariant()
				.Replace("%2d", "-").Replace("%5f", "_").Replace("%2e", ".").Replace("%21", "!")
				.Replace("%2a", "*").Replace("%28", "(").Replace("%29", ")");
			return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(encoded)));
		}
	}
}
