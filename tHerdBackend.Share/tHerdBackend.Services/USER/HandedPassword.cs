using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using tHerdBackend.Core.DTOs.USER;

namespace tHerdBackend.Services.USER
{
	/// <summary>
	/// 員工的密碼是管理員給的時候做記號，本人換掉之前不能使用後台。
	/// 記號存在 AspNetUserClaims，登入時會放進 cookie，後台每一頁檢查時不用查資料庫
	/// </summary>
	public static class HandedPassword
	{
		public const string ClaimType = "urn:app:handedPassword";

		/// <summary>登入當下有沒有記號</summary>
		public static bool IsIn(ClaimsPrincipal user) => user.HasClaim(c => c.Type == ClaimType);

		/// <summary>現在有沒有記號，以資料庫為準</summary>
		public static async Task<bool> HasHandedPasswordAsync(this UserManager<ApplicationUser> users, ApplicationUser user)
			=> (await users.GetClaimsAsync(user)).Any(c => c.Type == ClaimType);

		public static async Task MarkHandedPasswordAsync(this UserManager<ApplicationUser> users, ApplicationUser user)
		{
			if (!await users.HasHandedPasswordAsync(user))
				AccountEditor.Ensure(await users.AddClaimAsync(user, new Claim(ClaimType, "1")));
		}

		/// <summary>本人換了密碼之後要呼叫，不然下次登入還會被要求再換一次</summary>
		public static async Task ClearHandedPasswordAsync(this UserManager<ApplicationUser> users, ApplicationUser user)
		{
			var marks = (await users.GetClaimsAsync(user)).Where(c => c.Type == ClaimType).ToList();
			if (marks.Count > 0) AccountEditor.Ensure(await users.RemoveClaimsAsync(user, marks));
		}

		/// <summary>
		/// 本人用信裡的連結設定新密碼。設成和原本一樣的不算換過，也不說出來：
		/// 這時還沒確認連結有沒有效，說了會被拿來猜別人的密碼
		/// </summary>
		public static async Task<IdentityResult> ResetPasswordByLinkAsync(this UserManager<ApplicationUser> users, ApplicationUser user, string token, string newPassword)
		{
			var isSame = await users.CheckPasswordAsync(user, newPassword);
			var result = await users.ResetPasswordAsync(user, token, newPassword);
			if (result.Succeeded && !isSame) await users.ClearHandedPasswordAsync(user);
			return result;
		}
	}
}
