using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using tHerdBackend.Services.USER;

namespace tHerdBackend.USER.Rcl.Services
{
	/// <summary>重設密碼信需要的設定：寄信帳號，以及連結要用的後台網址</summary>
	public class PasswordResetLink
	{
		private readonly SmtpSettings _smtp;
		private readonly IConfiguration _config;
		private readonly IHostEnvironment _env;

		public PasswordResetLink(IOptions<SmtpSettings> smtp, IConfiguration config, IHostEnvironment env)
		{
			_smtp = smtp.Value;
			_config = config;
			_env = env;
		}

		/// <summary>設定齊全、信寄得出去，登入頁才放忘記密碼</summary>
		public bool IsReady(HttpRequest request) => _smtp.IsConfigured && BaseUrl(request) != null;

		// 用設定好的後台網址。請求的 Host 可以偽造，拿來組連結會把重設碼送到別人的網站；只有本機開發才用請求的網址
		public string? BaseUrl(HttpRequest request)
		{
			var url = _config["Auth:AdminPublicBaseUrl"];
			if (!string.IsNullOrWhiteSpace(url)) return url.TrimEnd('/');
			return _env.IsDevelopment() ? $"{request.Scheme}://{request.Host}" : null;
		}
	}
}
