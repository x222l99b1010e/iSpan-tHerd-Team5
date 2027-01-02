using Microsoft.AspNetCore.Identity;
using tHerdBackend.Core.Utilities;

namespace tHerdBackend.Services.USER
{
	public static class AccountRules
	{
		/// <summary>密碼、鎖定與帳號名稱的規則，前台 API 與後台共用。要不要先驗證信箱兩邊不同，各自設定</summary>
		public static void ApplyAccountRules(this IdentityOptions options)
		{
			options.Password.RequiredLength = 8;
			options.Password.RequireDigit = true;
			options.Password.RequireLowercase = true;
			options.Password.RequireUppercase = true;
			options.Password.RequireNonAlphanumeric = true;

			options.Lockout.MaxFailedAccessAttempts = 5;
			options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
			options.Lockout.AllowedForNewUsers = true;

			options.User.RequireUniqueEmail = true;
			options.User.AllowedUserNameCharacters = UserProfileRules.UserNameCharacters;
		}
	}
}
