using tHerdBackend.Services.Common;

namespace tHerdBackend.Tests.Common
{
	/// <summary>後台編輯器內容的過濾：前台會直接當成 HTML 顯示</summary>
	public class HtmlWhitelistTests
	{
		[Theory]
		[InlineData("<script>alert(1)</script>好", "好")]
		[InlineData("<img src=\"x\" onerror=\"alert(1)\">", "<img src=\"x\">")]
		[InlineData("<a href=\"javascript:alert(1)\">按</a>", "<a>按</a>")]
		[InlineData("<a href=\"java\tscript:alert(1)\">按</a>", "<a>按</a>")]
		[InlineData("<a href=\"java&#115;cript:alert(1)\">按</a>", "<a>按</a>")]
		[InlineData("<img src=\"data:image/svg+xml,x\">", "<img>")]
		[InlineData("<svg><script>alert(1)</script></svg>好", "好")]
		[InlineData("<iframe src=\"https://evil.example/\"></iframe>好", "好")]
		[InlineData("<<p>好", "&lt;<p>好")]
		public void 會執行程式的寫法都拿掉(string html, string expected)
		{
			Assert.Equal(expected, HtmlWhitelist.Sanitize(html));
			Assert.Equal(expected, HtmlWhitelist.SanitizeRich(html));
		}

		[Theory]
		[InlineData("<p style=\"background:url(//evil.example)\">好</p>", "<p>好</p>")]
		[InlineData("<p style=\"color:red;position:fixed\">好</p>", "<p style=\"color: red\">好</p>")]
		public void 樣式只留排版用的(string html, string expected) => Assert.Equal(expected, HtmlWhitelist.SanitizeRich(html));

		[Theory]
		[InlineData("https://www.youtube.com/embed/abc", true)]
		[InlineData("https://player.vimeo.com/video/1", true)]
		[InlineData("https://www.youtube.com.evil.example/embed/abc", false)]
		[InlineData("https://user:pw@www.youtube.com/embed/abc", false)]
		[InlineData("http://www.youtube.com/embed/abc", false)]
		public void 內嵌影片只收指定的網站(string url, bool isAllowed)
			=> Assert.Equal(isAllowed, HtmlWhitelist.SanitizeRich($"<iframe src=\"{url}\"></iframe>").Contains("<iframe"));

		[Theory]
		[InlineData("都是台灣人熱愛的<a href=\"/x\"><strong>保健食品</strong></a>，其以", "都是台灣人熱愛的保健食品，其以")]
		[InlineData("<p>第一段</p><p>第二段</p>", "第一段  第二段")]
		[InlineData("第一行<br>第二行", "第一行 第二行")]
		public void 取純文字時只有換段才留空白(string html, string expected) => Assert.Equal(expected, HtmlWhitelist.ToText(html));
	}
}
