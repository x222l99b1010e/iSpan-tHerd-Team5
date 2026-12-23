using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace tHerdBackend.Core.Utilities
{
	/// <summary>
	/// 沒有異動時間欄位的資料，用內容算出版本：打開表單時帶著，存檔時內容對不上就是被別人改過
	/// </summary>
	public static class ContentVersion
	{
		public static string Of(params object?[] values)
		{
			var text = string.Join('\n', values.Select(v => Convert.ToString(v, CultureInfo.InvariantCulture)));
			return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];
		}
	}
}
