using System.Text.Json;
using tHerdBackend.Services.CNT;

namespace tHerdBackend.CNT.Rcl.Helpers
{
	/// <summary>
	/// 後台頁面顯示區塊內容用的小工具：所有要放進 Html.Raw、src、href 的值都先過 <see cref="CntBlockContent"/>。
	/// </summary>
	public static class CntBlockView
	{
		/// <summary>文字區塊的 HTML（過白名單後才能交給 Html.Raw）。</summary>
		public static string RichHtml(string? content)
			=> CntBlockContent.ToSafeContent("richtext", content);

		/// <summary>圖片、影片的網址；不合法回空字串。</summary>
		public static string SafeUrl(string? url)
			=> CntBlockContent.TryNormalizeUrl(url, allowRelative: true, out var u) ? u : string.Empty;

		/// <summary>YouTube／Vimeo 的內嵌網址；不是這兩家回 null。</summary>
		public static string? EmbedUrl(string? url) => CntBlockContent.ToEmbedUrl(url);

		/// <summary>CTA 區塊的文字與連結（連結不合法回 "#"）。</summary>
		public static (string Text, string Url) Cta(string? content)
		{
			var text = "未命名 CTA";
			var url = "#";
			try
			{
				using var doc = JsonDocument.Parse(CntBlockContent.ToSafeContent("cta", content));
				if (doc.RootElement.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(t.GetString()))
					text = t.GetString()!;
				if (doc.RootElement.TryGetProperty("url", out var u) && u.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(u.GetString()))
					url = u.GetString()!;
			}
			catch (JsonException)
			{
				// 已經是安全過的 JSON，不會到這裡；保險起見回預設值
			}
			return (text, url);
		}
	}
}
