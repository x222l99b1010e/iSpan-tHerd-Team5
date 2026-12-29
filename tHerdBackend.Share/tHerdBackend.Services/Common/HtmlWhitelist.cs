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
	/// 前台的 safeHtml.js 會再過濾一次，兩邊的清單要一致，改一邊時另一邊也要改。
	///
	/// 兩種模式：
	/// - <see cref="Sanitize"/>：一般模式（FAQ、品牌介紹、客服訊息等），只有文字排版、連結、圖片、表格。
	/// - <see cref="SanitizeRich"/>：文章內容區塊用，另外放行 picture／source、video／audio、
	///   YouTube／Vimeo 的內嵌（其他網址的 iframe 一律移除）、id、安全的 style（只收排版相關屬性，不收 url()、expression）。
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

		// 文章模式多放行的標籤
		private static readonly HashSet<string> RichTags = new(StringComparer.OrdinalIgnoreCase)
		{
			"picture", "source", "video", "audio", "time", "aside"
		};

		// 不只移除標籤，連同內容一起移除
		private static readonly HashSet<string> DropWithContent = new(StringComparer.OrdinalIgnoreCase)
		{
			"script", "style", "iframe", "object", "embed", "noscript", "template", "textarea", "select", "svg", "math"
		};

		private static readonly HashSet<string> VoidTags = new(StringComparer.OrdinalIgnoreCase) { "br", "hr", "img", "col", "source" };

		private static readonly HashSet<string> AllowedAttrs = new(StringComparer.OrdinalIgnoreCase)
		{
			"href", "src", "alt", "title", "target", "width", "height", "colspan", "rowspan", "class"
		};

		// 文章模式多放行的屬性
		private static readonly HashSet<string> RichAttrs = new(StringComparer.OrdinalIgnoreCase)
		{
			"id", "style", "srcset", "sizes", "media", "type", "loading", "datetime", "border",
			"poster", "preload", "controls", "loop", "muted", "playsinline"
		};

		private static readonly HashSet<string> BooleanAttrs = new(StringComparer.OrdinalIgnoreCase)
		{
			"controls", "loop", "muted", "playsinline"
		};

		private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);

		private static readonly Regex TagRegex = new(
			@"\G<\s*(/?)\s*([a-zA-Z][a-zA-Z0-9]*)((?:\s+[^\s""'>/=]+(?:\s*=\s*(?:""[^""]*""|'[^']*'|[^\s""'=<>`]+))?)*)\s*(/?)\s*>",
			RegexOptions.Compiled | RegexOptions.CultureInvariant, MatchTimeout);

		private static readonly Regex AttrRegex = new(
			@"([^\s""'>/=]+)(?:\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s""'=<>`]+)))?",
			RegexOptions.Compiled | RegexOptions.CultureInvariant, MatchTimeout);

		private static readonly Regex CommentRegex = new(@"\G<!--.*?(-->|$)", RegexOptions.Compiled | RegexOptions.Singleline, MatchTimeout);

		private static readonly Regex SizeRegex = new(@"^\d{1,4}%?$", RegexOptions.Compiled | RegexOptions.CultureInvariant, MatchTimeout);
		private static readonly Regex IdRegex = new(@"^[A-Za-z][A-Za-z0-9_\-:.]{0,99}$", RegexOptions.Compiled | RegexOptions.CultureInvariant, MatchTimeout);
		private static readonly Regex MediaQueryRegex = new(@"^[A-Za-z0-9\s:(),.%\-<>=/]{1,200}$", RegexOptions.Compiled | RegexOptions.CultureInvariant, MatchTimeout);
		private static readonly Regex MimeRegex = new(@"^[A-Za-z0-9/+.;=\s\-]{1,100}$", RegexOptions.Compiled | RegexOptions.CultureInvariant, MatchTimeout);
		private static readonly Regex DateTimeRegex = new(@"^[0-9T:+\-.Z ]{1,40}$", RegexOptions.Compiled | RegexOptions.CultureInvariant, MatchTimeout);
		private static readonly Regex SrcsetDescriptorRegex = new(@"^\d{1,5}(\.\d{1,3})?[wx]$", RegexOptions.Compiled | RegexOptions.CultureInvariant, MatchTimeout);
		private static readonly Regex StyleFunctionRegex = new(@"\b(?:rgb|rgba|hsl|hsla)\(\s*[0-9.,%\s/]+\)", RegexOptions.Compiled | RegexOptions.CultureInvariant, MatchTimeout);
		private static readonly Regex StyleValueRegex = new(@"^[#a-z0-9%.\s,\-+]*$", RegexOptions.Compiled | RegexOptions.CultureInvariant, MatchTimeout);

		// style 只收排版相關的屬性（沒有 position、z-index、background-image、behavior 等）
		private static readonly HashSet<string> StyleProps = new(StringComparer.OrdinalIgnoreCase)
		{
			"width", "height", "max-width", "max-height", "min-width", "min-height",
			"text-align", "vertical-align", "color", "background-color",
			"font-size", "font-weight", "font-style", "text-decoration", "line-height", "letter-spacing",
			"margin", "margin-top", "margin-right", "margin-bottom", "margin-left",
			"padding", "padding-top", "padding-right", "padding-bottom", "padding-left",
			"border", "border-top", "border-right", "border-bottom", "border-left",
			"border-color", "border-style", "border-width", "border-radius", "border-collapse", "border-spacing",
			"list-style-type", "float", "display"
		};

		private static readonly HashSet<string> StyleDenyWords = new(StringComparer.OrdinalIgnoreCase)
		{
			"url", "expression", "javascript", "import", "behavior", "binding"
		};

		private static readonly HashSet<string> DisplayValues = new(StringComparer.OrdinalIgnoreCase)
		{
			"block", "inline", "inline-block", "none", "table", "table-cell"
		};

		private static readonly Regex EndTagRegex = new(@"<\s*/\s*([A-Za-z][A-Za-z0-9]*)\s*>", RegexOptions.Compiled | RegexOptions.CultureInvariant, MatchTimeout);

		// 字裡面的標籤，拿掉時前後的字要接在一起
		private static readonly Regex InlineTagRegex = new(@"</?(?:a|b|code|em|i|mark|s|small|span|strong|sub|sup|u)(?=[\s/>])[^>]*>", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, MatchTimeout);

		private static readonly Regex AnyTagRegex = new("<[^>]*>", RegexOptions.Compiled | RegexOptions.CultureInvariant, MatchTimeout);

		public const int MaxLength = 200_000;

		/// <summary>只留文字：拿掉標籤（換段、換行的地方留空白）、還原 HTML 實體。用在清單預覽、檢查內容是不是空白，不能當成安全的 HTML 輸出</summary>
		public static string ToText(string? html)
			=> WebUtility.HtmlDecode(AnyTagRegex.Replace(InlineTagRegex.Replace(html ?? string.Empty, ""), " ")).Trim();

		/// <summary>一般模式。內容超過 <see cref="MaxLength"/> 會丟 ArgumentException。</summary>
		public static string Sanitize(string? html) => Run(html, rich: false, enforceLength: true);

		/// <summary>文章模式（寫入前用）。內容超過 <see cref="MaxLength"/> 會丟 ArgumentException。</summary>
		public static string SanitizeRich(string? html) => Run(html, rich: true, enforceLength: true);

		/// <summary>文章模式（顯示前再過濾一次，舊資料或直接寫進資料庫的內容也擋得到）。不限長度、不丟例外。</summary>
		public static string SanitizeRichForDisplay(string? html) => Run(html, rich: true, enforceLength: false);

		private static string Run(string? html, bool rich, bool enforceLength)
		{
			if (string.IsNullOrEmpty(html))
				return html ?? string.Empty;
			if (enforceLength && html.Length > MaxLength)
				throw new ArgumentException($"內容過長（最多 {MaxLength} 字）");
			try
			{
				return SanitizeCore(html, rich);
			}
			catch (RegexMatchTimeoutException)
			{
				// 解析逾時（異常輸入）：整段當純文字編碼，不輸出任何標籤
				return WebUtility.HtmlEncode(html);
			}
		}

		/// <summary>對應結尾標籤之後的位置；後面沒有這個結尾標籤就回 null</summary>
		private static int? AfterEndTag(string html, string name, int start, HashSet<string> withoutEnd)
		{
			if (withoutEnd.Contains(name)) return null;
			for (var m = EndTagRegex.Match(html, start); m.Success; m = m.NextMatch())
				if (m.Groups[1].Value.Equals(name, StringComparison.OrdinalIgnoreCase)) return m.Index + m.Length;
			withoutEnd.Add(name);
			return null;
		}

		private static string SanitizeCore(string html, bool rich)
		{
			var withoutEnd = new HashSet<string>(); // 後面已經沒有結尾的標籤，不用每次都掃到底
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

					// 文章模式：只放行 YouTube／Vimeo 的內嵌，其他網址的 iframe 整個移除
					if (rich && name == "iframe")
					{
						if (!closing)
						{
							AppendEmbed(sb, m.Groups[3].Value);
							i = AfterEndTag(html, name, i, withoutEnd) ?? i; // 內嵌的備用文字不輸出
						}
						continue;
					}

					if (DropWithContent.Contains(name))
					{
						if (!closing)
						{
							// 跳到對應的結束標籤之後（找不到就丟掉剩下全部）
							i = AfterEndTag(html, name, i, withoutEnd) ?? html.Length;
						}
						continue;
					}

					if (!AllowedTags.Contains(name) && !(rich && RichTags.Contains(name)))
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
						if (!AllowedAttrs.Contains(attr) && !(rich && RichAttrs.Contains(attr)))
							continue;
						var raw = a.Groups[2].Success ? a.Groups[2].Value
							: a.Groups[3].Success ? a.Groups[3].Value
							: a.Groups[4].Value;
						var value = WebUtility.HtmlDecode(raw).Trim();

						if (BooleanAttrs.Contains(attr))
						{
							// 只有影音標籤才有意義
							if (name == "video" || name == "audio")
								sb.Append(' ').Append(attr);
							continue;
						}

						if ((attr == "href" || attr == "src" || attr == "poster") && !IsSafeUrl(value, attr != "href"))
							continue;
						if ((attr == "width" || attr == "height" || attr == "colspan" || attr == "rowspan") && !SizeRegex.IsMatch(value))
							continue;
						if (attr == "target" && value != "_blank" && value != "_self")
							continue;

						if (rich)
						{
							if (attr == "id" && !IdRegex.IsMatch(value)) continue;
							if (attr == "srcset" && !IsSafeSrcset(value)) continue;
							if ((attr == "sizes" || attr == "media") && !MediaQueryRegex.IsMatch(value)) continue;
							if (attr == "type" && !MimeRegex.IsMatch(value)) continue;
							if (attr == "datetime" && !DateTimeRegex.IsMatch(value)) continue;
							if (attr == "border" && !Regex.IsMatch(value, @"^\d{1,2}$", RegexOptions.None, MatchTimeout)) continue;
							if (attr == "loading" && value != "lazy" && value != "eager") continue;
							if (attr == "preload" && value != "none" && value != "metadata" && value != "auto") continue;
							if (attr == "style")
							{
								var style = SanitizeStyle(value);
								if (style.Length == 0) continue;
								value = style;
							}
						}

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

		// 只收 http、https、相對路徑與「//」開頭的網址，連結另外可以是 mailto；javascript:、data: 等都不收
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

		// srcset：以逗號分隔，每一項是「網址 [寬度或倍率]」，網址都要通過檢查
		private static bool IsSafeSrcset(string value)
		{
			if (value.Length == 0 || value.Length > 4000)
				return false;
			var items = value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
			if (items.Length == 0 || items.Length > 20)
				return false;
			foreach (var item in items)
			{
				var parts = item.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
				if (parts.Length == 0 || parts.Length > 2)
					return false;
				if (!IsSafeUrl(parts[0], true))
					return false;
				if (parts.Length == 2 && !SrcsetDescriptorRegex.IsMatch(parts[1]))
					return false;
			}
			return true;
		}

		// style 屬性：逐項檢查屬性名稱與值，不合格的整項丟掉，全部不合格就回空字串
		private static string SanitizeStyle(string style)
		{
			if (style.Length > 1000)
				return string.Empty;

			var kept = new List<string>();
			foreach (var decl in style.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
			{
				var colon = decl.IndexOf(':');
				if (colon <= 0)
					continue;
				var prop = decl[..colon].Trim().ToLowerInvariant();
				var val = decl[(colon + 1)..].Trim().ToLowerInvariant();
				if (!StyleProps.Contains(prop) || val.Length == 0 || val.Length > 100)
					continue;
				if (StyleDenyWords.Any(w => val.Contains(w)))
					continue;
				// rgb()／hsl() 先拿掉，剩下的只能是英數、空白、# % . , - +（沒有括號、引號、斜線、反斜線）
				var rest = StyleFunctionRegex.Replace(val, "x");
				if (!StyleValueRegex.IsMatch(rest))
					continue;
				if (prop == "display" && !DisplayValues.Contains(val))
					continue;
				kept.Add($"{prop}: {val}");
			}
			return string.Join("; ", kept);
		}

		// 內嵌框架：只收 https 的 YouTube／Vimeo 內嵌網址，輸出時屬性全部重組
		private static void AppendEmbed(StringBuilder sb, string rawAttrs)
		{
			string? src = null, title = null, width = null, height = null;
			foreach (Match a in AttrRegex.Matches(rawAttrs))
			{
				var attr = a.Groups[1].Value.ToLowerInvariant();
				var raw = a.Groups[2].Success ? a.Groups[2].Value
					: a.Groups[3].Success ? a.Groups[3].Value
					: a.Groups[4].Value;
				var value = WebUtility.HtmlDecode(raw).Trim();
				switch (attr)
				{
					case "src": src = value; break;
					case "title": title = value; break;
					case "width": if (SizeRegex.IsMatch(value)) width = value; break;
					case "height": if (SizeRegex.IsMatch(value)) height = value; break;
				}
			}

			var embed = NormalizeEmbedUrl(src);
			if (embed == null)
				return;

			sb.Append("<iframe src=\"").Append(WebUtility.HtmlEncode(embed)).Append('"');
			if (width != null) sb.Append(" width=\"").Append(width).Append('"');
			if (height != null) sb.Append(" height=\"").Append(height).Append('"');
			if (!string.IsNullOrWhiteSpace(title))
				sb.Append(" title=\"").Append(WebUtility.HtmlEncode(title.Length > 200 ? title[..200] : title)).Append('"');
			sb.Append(" frameborder=\"0\" loading=\"lazy\" referrerpolicy=\"strict-origin-when-cross-origin\" allowfullscreen></iframe>");
		}

		/// <summary>
		/// 內嵌網址檢查：必須是 https（或 // 開頭）、沒有帳號密碼、標準連接埠，
		/// 主機是 YouTube 或 Vimeo 的內嵌路徑。通過回傳標準化網址，否則回 null。
		/// </summary>
		public static string? NormalizeEmbedUrl(string? src)
		{
			if (string.IsNullOrWhiteSpace(src) || src.Length > 2048)
				return null;
			var url = src.Trim();
			if (url.StartsWith("//"))
				url = "https:" + url;
			if (!Uri.TryCreate(url, UriKind.Absolute, out var u))
				return null;
			if (u.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(u.UserInfo) || !u.IsDefaultPort)
				return null;

			var host = u.Host.ToLowerInvariant();
			var path = u.AbsolutePath;
			var ok = ((host == "www.youtube.com" || host == "youtube.com" || host == "www.youtube-nocookie.com") && path.StartsWith("/embed/", StringComparison.Ordinal))
				|| (host == "player.vimeo.com" && path.StartsWith("/video/", StringComparison.Ordinal));
			return ok ? u.AbsoluteUri : null;
		}
	}
}
