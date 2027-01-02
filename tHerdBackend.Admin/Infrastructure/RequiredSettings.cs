using tHerdBackend.Services.Common;

namespace tHerdBackend.Admin.Infrastructure
{
	/// <summary>後台必填的設定；兩個資料庫連線字串在 Program.cs 另外檢查</summary>
	public static class RequiredSettings
	{
		private static readonly string[] Always =
		[
			"Jwt:Issuer", "Jwt:Audience", "Jwt:SigningKey",
			"CloudinarySettings:CloudName", "CloudinarySettings:ApiKey", "CloudinarySettings:ApiSecret",
			"CustomerChat:HubUrl"
		];

		// 少了只有寄信的功能不能用
		private static readonly string[] ForRelease = ["SmtpSettings:smtpMailAddress", "SmtpSettings:smtpMailPassword"];

		public static string[] Check(IConfiguration config, IHostEnvironment env)
			=> SettingsCheck.Require(config, env.IsDevelopment(), Always, ForRelease, []);
	}
}
