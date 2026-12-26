using System.Security.Cryptography;
using System.Text;
using System.Web;

namespace tHerdBackend.Tests.Support
{
	/// <summary>替測試用的付款通知簽章。金鑰是隨便取的，不是真的商店</summary>
	public static class EcpaySignature
	{
		private const string HashKey = "test-key";
		private const string HashIv = "test-iv";

		public static readonly Dictionary<string, string?> Settings = new()
		{
			["ECPay:Payment:HashKey"] = HashKey,
			["ECPay:Payment:HashIV"] = HashIv
		};

		/// <summary>照綠界文件的步驟計算。欄位只用英數字、空白與斜線冒號，不處理編碼方式不同的符號</summary>
		public static string Of(IReadOnlyDictionary<string, string> fields)
		{
			var sorted = fields.OrderBy(f => f.Key, StringComparer.OrdinalIgnoreCase).Select(f => $"{f.Key}={f.Value}");
			var encoded = HttpUtility.UrlEncode($"HashKey={HashKey}&{string.Join('&', sorted)}&HashIV={HashIv}").ToLowerInvariant();
			return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(encoded)));
		}
	}
}
