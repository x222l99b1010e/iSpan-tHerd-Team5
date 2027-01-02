using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;

namespace tHerdBackend.USER.Rcl.Services
{
	/// <summary>
	/// 後台登入後多久沒使用要重新登入。期間內有使用就重新計算；網頁自己定時送的請求不算使用，
	/// 不然開著儀表板或即時客服離開，登入永遠不會過期
	/// </summary>
	public static class StaffSession
	{
		public static readonly TimeSpan Remembered = TimeSpan.FromDays(14);

		/// <summary>登入時沒有勾「記住我」</summary>
		public static readonly TimeSpan NotRemembered = TimeSpan.FromHours(8);

		/// <summary>網頁自動送出的請求帶這個標頭，前端在 admin-common.js 的 tHerd.automatic</summary>
		public const string AutomaticHeader = "X-Automatic";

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
			options.Events.OnCheckSlidingExpiration = context =>
			{
				if (IsAutomatic(context.Request)) context.ShouldRenew = false;
				return Task.CompletedTask;
			};
			// 每分鐘比對帳號狀態之後會換發登入，期限也會跟著重算
			var validate = options.Events.OnValidatePrincipal;
			options.Events.OnValidatePrincipal = async context =>
			{
				await validate(context);
				if (IsAutomatic(context.Request)) context.ShouldRenew = false;
			};
		}

		private static bool IsAutomatic(HttpRequest request) => request.Headers.ContainsKey(AutomaticHeader);
	}
}
