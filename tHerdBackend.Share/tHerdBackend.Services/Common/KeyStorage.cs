using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace tHerdBackend.Services.Common
{
	public static class KeyStorage
	{
		/// <summary>
		/// 登入 cookie、防偽 token、信件裡的確認與重設連結都用這組金鑰加密，存起來重啟或換資料夾部署才不會全部失效。
		/// 拿到金鑰就能偽造登入，所以放在專案資料夾以外，並用 Windows 帳號加密。
		/// 位置可用 DataProtection:KeyPath 指定，預設在執行帳號的 LocalAppData
		/// </summary>
		/// <param name="site">網站名稱。每個網站各用一組，不能互相解開</param>
		/// <param name="folder">沒有指定位置時的資料夾名稱</param>
		public static IServiceCollection AddKeyStorage(this IServiceCollection services, IConfiguration config, string site, string folder)
		{
			var path = config["DataProtection:KeyPath"];
			if (string.IsNullOrWhiteSpace(path))
				path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "tHerd", folder);

			var protection = services.AddDataProtection()
				.SetApplicationName(site)
				.PersistKeysToFileSystem(new DirectoryInfo(path));
			if (OperatingSystem.IsWindows())
				protection.ProtectKeysWithDpapi();
			return services;
		}
	}
}
