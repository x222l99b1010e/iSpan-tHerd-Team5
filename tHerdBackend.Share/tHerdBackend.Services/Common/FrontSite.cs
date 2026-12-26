using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace tHerdBackend.Services.Common
{
	/// <summary>
	/// 前台網站的網址，信件連結與登入、付款後的轉址都用它。請求的 Host 可以偽造，不能拿來組連結；
	/// 只有本機開發可以不設定
	/// </summary>
	public class FrontSite
	{
		private const string Key = "Auth:FrontBaseUrl";
		private readonly string _baseUrl;

		public FrontSite(IConfiguration config, IHostEnvironment env)
		{
			_baseUrl = BaseUrl(config, env) ?? throw new InvalidOperationException($"沒有設定 {Key}（前台對外網址）");
		}

		/// <summary>前台網址，結尾沒有「/」。不是本機開發又沒有設定時回傳 null</summary>
		public static string? BaseUrl(IConfiguration config, IHostEnvironment env)
		{
			var url = config[Key];
			if (string.IsNullOrWhiteSpace(url)) url = env.IsDevelopment() ? "http://localhost:5173" : null;
			return url?.TrimEnd('/');
		}

		public string Url(string path) => _baseUrl + SafePath(path);

		/// <summary>只接受站內路徑（「/」開頭，不能是「//」或「/\」），免得被導到別的網站</summary>
		public static string SafePath(string? path)
			=> path != null && path.StartsWith('/') && !path.StartsWith("//") && !path.StartsWith("/\\") ? path : "/";
	}
}
