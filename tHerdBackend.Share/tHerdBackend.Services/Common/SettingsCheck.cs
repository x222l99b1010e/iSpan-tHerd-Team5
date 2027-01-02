using Microsoft.Extensions.Configuration;

namespace tHerdBackend.Services.Common
{
	/// <summary>啟動時一次列出還沒填的設定，免得等使用到那個功能才出錯。每個設定的用途見 README</summary>
	public static class SettingsCheck
	{
		/// <summary>
		/// 少了必要設定就丟例外；回傳本機開發時還沒填、但不擋啟動的設定。
		/// always 一定要填；release 少了只有那個功能不能用，本機開發提醒就好，其他環境不啟動；
		/// hasLocalDefault 是本機開發有預設值的
		/// </summary>
		public static string[] Require(IConfiguration config, bool isDevelopment, string[] always, string[] release, string[] hasLocalDefault)
		{
			string[] Missing(string[] keys) => [.. keys.Where(key => string.IsNullOrWhiteSpace(config[key]))];

			var required = Missing(isDevelopment ? always : [.. always, .. release, .. hasLocalDefault]);
			if (required.Length > 0) throw new InvalidOperationException($"還沒填的設定：{string.Join("、", required)}");
			return Missing(release);
		}
	}
}
