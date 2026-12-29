namespace tHerdBackend.Core.Utilities
{
	/// <summary>
	/// 後台填的連結前台會直接打開，只接受站內路徑與 http、https 網址；
	/// javascript: 這類連結會在會員的瀏覽器執行
	/// </summary>
	public static class SafeLink
	{
		public static bool IsAllowed(string url)
			=> url.StartsWith('/')
				? IsSitePath(url)
				: Uri.TryCreate(url, UriKind.Absolute, out var absolute) && (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps);

		/// <summary>
		/// 站內路徑：「/」開頭，但不能是會跳到別的網站的「//」「/\」。
		/// 瀏覽器會忽略網址裡的換行與定位字元，夾在中間的也不收
		/// </summary>
		public static bool IsSitePath(string path)
			=> path.StartsWith('/') && (path.Length == 1 || path[1] is not ('/' or '\\')) && !path.Any(char.IsControl);
	}
}
