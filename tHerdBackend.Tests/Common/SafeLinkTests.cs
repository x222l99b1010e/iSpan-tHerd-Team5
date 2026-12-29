using tHerdBackend.Core.Utilities;
using tHerdBackend.Services.CNT;
using tHerdBackend.Services.Common;

namespace tHerdBackend.Tests.Common
{
	/// <summary>後台填的連結與登入後要回到的頁面：不能把人帶到別的網站，也不能執行程式</summary>
	public class SafeLinkTests
	{
		[Theory]
		[InlineData("/")]
		[InlineData("/prod/1?q=a#b")]
		public void 站內路徑可以用(string path)
		{
			Assert.True(SafeLink.IsAllowed(path));
			Assert.Equal(path, FrontSite.SafePath(path));
			Assert.True(CntBlockContent.TryNormalizeUrl(path, allowRelative: true, out _));
		}

		[Theory]
		[InlineData("//evil.example")]
		[InlineData("/\\evil.example")]
		[InlineData("/\t/evil.example")]
		[InlineData("/\n\\evil.example")]
		[InlineData("javascript:alert(1)")]
		[InlineData("data:text/html,x")]
		[InlineData("prod/1")]
		[InlineData("")]
		public void 會離開網站或執行程式的不能用(string url)
		{
			Assert.False(SafeLink.IsAllowed(url));
			Assert.Equal("/", FrontSite.SafePath(url));
			Assert.False(CntBlockContent.TryNormalizeUrl(url, allowRelative: true, out _));
		}

		[Fact]
		public void 外部網址只能當連結不能當登入後的頁面()
		{
			Assert.True(SafeLink.IsAllowed("https://example.com/a"));
			Assert.Equal("/", FrontSite.SafePath("https://example.com/a"));
		}
	}
}
