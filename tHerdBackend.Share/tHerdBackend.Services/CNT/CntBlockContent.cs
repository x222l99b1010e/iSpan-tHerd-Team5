using System.Text.Json;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Services.Common;

namespace tHerdBackend.Services.CNT
{
	/// <summary>
	/// 文章內容區塊（CNT_PageBlock）的內容檢查與過濾：後台存檔前用 Check／Sanitize，
	/// 前台 API 與後台顯示前用 <see cref="ToSafeContent"/> 再過濾一次（舊資料、直接寫資料庫的內容也擋得到）。
	/// 區塊內容會被前台用 v-html、video src、window.open 直接使用，所以連結只收 http、https 與站內路徑。
	/// </summary>
	public static class CntBlockContent
	{
		public static readonly string[] BlockTypes = { "richtext", "image", "video", "cta" };

		public const int MaxUrlLength = 2048;
		public const int MaxCtaTextLength = 100;
		public const int MaxCtaFieldLength = 500;

		/// <summary>區塊類型轉成小寫並確認在白名單內；不合法回 null。</summary>
		public static string? NormalizeBlockType(string? blockType)
		{
			var t = (blockType ?? "").Trim().ToLowerInvariant();
			return BlockTypes.Contains(t) ? t : null;
		}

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

		/// <summary>文字區塊存檔前過濾；過長或過濾後沒有內容會丟 <see cref="UserFacingException"/>。</summary>
		public static string SanitizeRichText(string? html)
		{
			string clean;
			try
			{
				clean = HtmlWhitelist.SanitizeRich(html);
			}
			catch (ArgumentException)
			{
				throw new UserFacingException($"文字內容過長（最多 {HtmlWhitelist.MaxLength} 字）");
			}

			if (string.IsNullOrWhiteSpace(clean))
				throw new UserFacingException("文字內容沒有可用的內容（可能全是不允許的標籤）");
			return clean;
		}

		/// <summary>影片區塊：網址要合法，回傳要存的網址；不合法丟 <see cref="UserFacingException"/>。</summary>
		public static string CheckVideoUrl(string? url)
		{
			if (!TryNormalizeUrl(url, allowRelative: true, out var normalized))
				throw new UserFacingException("影片連結只接受 http、https 開頭的網址（或站內路徑）");
			return normalized;
		}

		/// <summary>CTA 區塊：按鈕文字與連結檢查，回傳要存的 JSON 字串。</summary>
		public static string BuildCtaJson(string? text, string? url)
		{
			var t = (text ?? "").Trim();
			if (t.Length == 0)
				throw new UserFacingException("CTA 按鈕文字必填");
			if (t.Length > MaxCtaTextLength)
				throw new UserFacingException($"CTA 按鈕文字最多 {MaxCtaTextLength} 字");
			if (!TryNormalizeUrl(url, allowRelative: true, out var normalized))
				throw new UserFacingException("CTA 連結只接受 http、https 開頭的網址（或站內路徑）");

			return JsonSerializer.Serialize(new { text = t, url = normalized });
		}

		/// <summary>YouTube／Vimeo 的內嵌網址（https）；不是這兩家的內嵌網址回 null。後台預覽用。</summary>
		public static string? ToEmbedUrl(string? url) => HtmlWhitelist.NormalizeEmbedUrl(ToEmbedCandidate(url));

		// 一般分享網址（watch?v=、youtu.be/、vimeo.com/123）轉成內嵌網址；已經是 /embed/ 的原樣交給檢查
		private static string? ToEmbedCandidate(string? url)
		{
			if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var u))
				return url;
			if (u.Scheme != Uri.UriSchemeHttps)
				return null;

			var host = u.Host.ToLowerInvariant();
			if (host is "www.youtube.com" or "youtube.com" or "m.youtube.com" && u.AbsolutePath == "/watch")
			{
				var v = System.Web.HttpUtility.ParseQueryString(u.Query)["v"];
				return IsVideoId(v) ? $"https://www.youtube.com/embed/{v}" : null;
			}
			if (host == "youtu.be")
			{
				var id = u.AbsolutePath.Trim('/');
				return IsVideoId(id) ? $"https://www.youtube.com/embed/{id}" : null;
			}
			if (host is "vimeo.com" or "www.vimeo.com")
			{
				var id = u.AbsolutePath.Trim('/');
				return id.Length is > 0 and <= 12 && id.All(char.IsDigit) ? $"https://player.vimeo.com/video/{id}" : null;
			}
			return url;
		}

		private static bool IsVideoId(string? id)
			=> !string.IsNullOrEmpty(id) && id.Length <= 20 && id.All(ch => char.IsAsciiLetterOrDigit(ch) || ch == '-' || ch == '_');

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
