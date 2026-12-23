namespace tHerdBackend.Core.Utilities
{
	/// <summary>
	/// 後台填的連結前台會直接打開，只接受站內路徑（/ 開頭）與 http、https 網址；
	/// javascript: 這類連結會在會員的瀏覽器執行，//、/\ 開頭的會跳到站外
	/// </summary>
	public static class SafeLink
	{
		public static bool IsAllowed(string url)
			=> url.StartsWith('/')
				? !url.StartsWith("//") && !url.StartsWith("/\\")
				: Uri.TryCreate(url, UriKind.Absolute, out var absolute) && (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps);
	}
}
