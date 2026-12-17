using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace tHerdBackend.Services.Common
{
	/// <summary>
	/// 後台編輯器（TinyMCE）產生的 HTML 白名單過濾。
	/// 做法是「重組」：只輸出白名單內的標籤與屬性（屬性值重新編碼），
	/// 其他標籤移除、script/style 等連同內容移除、不成標籤的 &lt; &gt; 一律編碼。
	/// 前台用 v-html 顯示的內容存檔前都要經過這裡。
	/// </summary>
	public static class HtmlWhitelist
	{
		private static readonly HashSet<string> AllowedTags = new(StringComparer.OrdinalIgnoreCase)
		{
			"p", "br", "hr", "div", "span", "strong", "b", "em", "i", "u", "s", "sub", "sup", "small",
			"h1", "h2", "h3", "h4", "h5", "h6", "blockquote", "pre", "code",
			"ul", "ol", "li", "dl", "dt", "dd",
			"a", "img", "figure", "figcaption",
			"table", "thead", "tbody", "tfoot", "tr", "th", "td", "caption", "colgroup", "col"
		};

		// 不只移除標籤，連同內容一起移除
		private static readonly HashSet<string> DropWithContent = new(StringComparer.OrdinalIgnoreCase)
		{
			"script", "style", "iframe", "object", "embed", "noscript", "template", "textarea", "select", "svg", "math"
		};

		private static readonly HashSet<string> VoidTags = new(StringComparer.OrdinalIgnoreCase) { "br", "hr", "img", "col" };

		private static readonly HashSet<string> AllowedAttrs = new(StringComparer.OrdinalIgnoreCase)
		{
			"href", "src", "alt", "title", "target", "width", "height", "colspan", "rowspan", "class"
		};

		private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);

		private static readonly Regex TagRegex = new(
			@"\G<\s*(/?)\s*([a-zA-Z][a-zA-Z0-9]*)((?:\s+[^\s""'>/=]+(?:\s*=\s*(?:""[^""]*""|'[^']*'|[^\s""'=<>`]+))?)*)\s*(/?)\s*>",
			RegexOptions.Compiled | RegexOptions.CultureInvariant, MatchTimeout);

		private static readonly Regex AttrRegex = new(
			@"([^\s""'>/=]+)(?:\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s""'=<>`]+)))?",
			RegexOptions.Compiled | RegexOptions.CultureInvariant, MatchTimeout);

		private static readonly Regex CommentRegex = new(@"\G<!--.*?(-->|$)", RegexOptions.Compiled | RegexOptions.Singleline, MatchTimeout);

		public const int MaxLength = 200_000;

		public static string Sanitize(string? html)
		{
			if (string.IsNullOrEmpty(html))
				return html ?? string.Empty;
			if (html.Length > MaxLength)
				throw new ArgumentException($"內容過長（最多 {MaxLength} 字）");
			try
			{
				return SanitizeCore(html);
			}
			catch (RegexMatchTimeoutException)
			{
				// 解析逾時（異常輸入）：整段當純文字編碼，不輸出任何標籤
				return WebUtility.HtmlEncode(html);
			}
		}

		private static string SanitizeCore(string html)
		{

			var sb = new StringBuilder(html.Length);
			int i = 0;
			while (i < html.Length)
			{
				char c = html[i];
				if (c == '<')
				{
					var comment = CommentRegex.Match(html, i);
					if (comment.Success)
					{
						i += comment.Length; // 註解整段移除
						continue;
					}

					var m = TagRegex.Match(html, i);
					if (!m.Success)
					{
						sb.Append("&lt;");
						i++;
						continue;
					}

					bool closing = m.Groups[1].Value == "/";
					string name = m.Groups[2].Value.ToLowerInvariant();
					i += m.Length;

					if (DropWithContent.Contains(name))
					{
						if (!closing)
						{
							// 跳到對應的結束標籤之後（找不到就丟掉剩下全部）
							var end = new Regex(@"<\s*/\s*" + Regex.Escape(name) + @"\s*>", RegexOptions.IgnoreCase, MatchTimeout).Match(html, i);
							i = end.Success ? end.Index + end.Length : html.Length;
						}
						continue;
					}

					if (!AllowedTags.Contains(name))
						continue; // 不在白名單：標籤移除，內容（文字）保留

					if (closing)
					{
						if (!VoidTags.Contains(name))
							sb.Append("</").Append(name).Append('>');
						continue;
					}

					sb.Append('<').Append(name);
					foreach (Match a in AttrRegex.Matches(m.Groups[3].Value))
					{
						var attr = a.Groups[1].Value.ToLowerInvariant();
						if (!AllowedAttrs.Contains(attr))
							continue;
						var raw = a.Groups[2].Success ? a.Groups[2].Value
							: a.Groups[3].Success ? a.Groups[3].Value
							: a.Groups[4].Value;
						var value = WebUtility.HtmlDecode(raw).Trim();

						if ((attr == "href" || attr == "src") && !IsSafeUrl(value, attr == "src"))
							continue;
						if ((attr == "width" || attr == "height" || attr == "colspan" || attr == "rowspan") && !Regex.IsMatch(value, @"^\d{1,4}%?$", RegexOptions.None, MatchTimeout))
							continue;
						if (attr == "target" && value != "_blank" && value != "_self")
							continue;

						sb.Append(' ').Append(attr).Append("=\"").Append(WebUtility.HtmlEncode(value)).Append('"');
					}
					if (name == "a" && m.Groups[3].Value.Contains("_blank", StringComparison.OrdinalIgnoreCase))
						sb.Append(" rel=\"noopener noreferrer\"");
					sb.Append('>');
					continue;
				}

				if (c == '>')
				{
					sb.Append("&gt;");
					i++;
					continue;
				}

				sb.Append(c);
				i++;
			}
			return sb.ToString();
		}

		// 只允許 http、https、mailto（連結）與站內相對路徑；img 另外允許 data:image 以外的都擋
		private static bool IsSafeUrl(string url, bool isImage)
		{
			if (url.Length == 0 || url.Length > 2048)
				return false;
			// 去掉控制字元與空白後再判斷 scheme（避免 "java\tscript:" 這類寫法）
			var compact = new string(url.Where(ch => !char.IsControl(ch) && !char.IsWhiteSpace(ch)).ToArray());
			if (compact.StartsWith("//"))
				return true;
			var colon = compact.IndexOf(':');
			var slash = compact.IndexOfAny(new[] { '/', '?', '#' });
			if (colon < 0 || (slash >= 0 && slash < colon))
				return true; // 相對路徑
			var scheme = compact[..colon].ToLowerInvariant();
			return scheme == "http" || scheme == "https" || (!isImage && scheme == "mailto");
		}
	}
}
