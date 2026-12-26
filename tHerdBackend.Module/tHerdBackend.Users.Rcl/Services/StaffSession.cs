using Microsoft.AspNetCore.Authentication.Cookies;

namespace tHerdBackend.USER.Rcl.Services
{
	/// <summary>後台登入後多久沒使用要重新登入。期間內有使用就重新計算</summary>
	public static class StaffSession
	{
		public static readonly TimeSpan Remembered = TimeSpan.FromDays(14);

		/// <summary>登入時沒有勾「記住我」</summary>
		public static readonly TimeSpan NotRemembered = TimeSpan.FromHours(8);

		public static void Apply(CookieAuthenticationOptions options)
		{
			options.ExpireTimeSpan = Remembered;
			options.SlidingExpiration = true;
			// 之後每次延長都沿用這裡決定的長度
			options.Events.OnSigningIn = context =>
			{
				if (!context.Properties.IsPersistent) context.Properties.ExpiresUtc = context.Properties.IssuedUtc + NotRemembered;
				return Task.CompletedTask;
			};
		}
	}
}
