using System.Text.Json;
using tHerdBackend.Services.Common;

namespace tHerdBackend.Services.CNT
{
	/// <summary>
	/// 文章內容區塊（CNT_PageBlock）的連結檢查，以及輸出給前台 API 與後台頁面前的過濾
	/// （舊資料、直接寫資料庫的內容也擋得到）。前台會直接使用區塊的內容，所以連結只收 http、https 與站內路徑。
	/// </summary>
	public static class CntBlockContent
	{
		public const int MaxUrlLength = 2048;
		public const int MaxCtaFieldLength = 500;

		/// <summary>
		/// 連結檢查：只收 http、https 與「/」開頭的站內路徑；不收 javascript:、data:、vbscript: 等，
		/// 也不收含空白或控制字元、超過長度的網址。通過回 true 並回傳去掉前後空白的網址。
		/// </summary>
		public static bool TryNormalizeUrl(string? url, bool allowRelative, out string normalized)
		{
			normalized = string.Empty;
			if (string.IsNullOrWhiteSpace(url))
				return false;
			var u = url.Trim();
			if (u.Length > MaxUrlLength || u.Any(ch => char.IsControl(ch) || char.IsWhiteSpace(ch)))
				return false;

			if (allowRelative && u.StartsWith('/') && !u.StartsWith("//") && !u.Contains('\\'))
			{
				normalized = u;
				return true;
			}

			if (!Uri.TryCreate(u, UriKind.Absolute, out var parsed))
				return false;
			if (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps)
				return false;
			if (!string.IsNullOrEmpty(parsed.UserInfo))
				return false;

			normalized = u;
			return true;
		}

		/// <summary>
		/// 輸出給前台或後台頁面前的最後一道過濾：文字區塊走白名單，CTA 只留文字與合法連結，
		/// 圖片與影片的網址不合法就清空。
		/// </summary>
		public static string ToSafeContent(string? blockType, string? content)
		{
			switch ((blockType ?? "").Trim().ToLowerInvariant())
			{
				case "richtext":
					return HtmlWhitelist.SanitizeRichForDisplay(content);
				case "cta":
					return SafeCtaJson(content);
				case "image":
				case "video":
					return TryNormalizeUrl(content, allowRelative: true, out var url) ? url : string.Empty;
				default:
					return string.Empty;
			}
		}

		// CTA：只保留 text、url、title、desc 四個欄位，值不是字串或過長就捨棄，url 不合法就拿掉
		private static string SafeCtaJson(string? content)
		{
			if (string.IsNullOrWhiteSpace(content))
				return "{}";
			try
			{
				using var doc = JsonDocument.Parse(content);
				if (doc.RootElement.ValueKind != JsonValueKind.Object)
					return "{}";

				var result = new Dictionary<string, string>();
				foreach (var key in new[] { "text", "title", "desc", "url" })
				{
					if (!doc.RootElement.TryGetProperty(key, out var el) || el.ValueKind != JsonValueKind.String)
						continue;
					var value = el.GetString() ?? "";
					if (key == "url")
					{
						if (TryNormalizeUrl(value, allowRelative: true, out var url))
							result[key] = url;
						continue;
					}
					if (value.Length <= MaxCtaFieldLength)
						result[key] = value;
				}
				return JsonSerializer.Serialize(result);
			}
			catch (JsonException)
			{
				return "{}";
			}
		}
	}
}
