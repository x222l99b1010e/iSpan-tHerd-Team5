using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.USER.Rcl.Services
{
	/// <summary>
	/// 員工、會員、權限管理共用的帳號保護規則
	/// </summary>
	public static class AccountGuard
	{
		/// <summary>帳號有多個員工角色時，畫面顯示哪一個：超級管理員優先，其餘依名稱</summary>
		public static string? PrimaryRole(IEnumerable<string?> roleNames)
			=> roleNames.Where(n => n != null && n != RoleNames.Member)
						.OrderByDescending(n => n == RoleNames.SuperAdmin)
						.ThenBy(n => n, StringComparer.Ordinal)
						.FirstOrDefault();

		/// <summary>
		/// 對這個帳號做「停用、移除超級管理員角色」後，系統就沒有啟用中的超級管理員了。
		/// 檢查和寫入要在同一個 Serializable 交易裡，兩位超級管理員同時互相停用才擋得住
		/// </summary>
		public static async Task<bool> IsLastActiveSuperAdminAsync(ApplicationDbContext app, string userId)
		{
			var activeSuperAdmins = await (from ur in app.UserRoles
										   join r in app.Roles on ur.RoleId equals r.Id
										   join u in app.Users on ur.UserId equals u.Id
										   where r.Name == RoleNames.SuperAdmin && u.IsActive
										   select u.Id).ToListAsync();
			return activeSuperAdmins.Count == 1 && activeSuperAdmins[0] == userId;
		}

		/// <summary>Identity 的錯誤轉成給使用者看的一句話；Email 就是登入帳號，重複時只說一次</summary>
		public static string Describe(IdentityResult result)
		{
			var errors = result.Errors.ToList();
			if (errors.Any(e => e.Code == nameof(IdentityErrorDescriber.DuplicateEmail)))
				errors.RemoveAll(e => e.Code == nameof(IdentityErrorDescriber.DuplicateUserName));
			return string.Join("；", errors.Select(e => e.Description.TrimEnd('。')));
		}

		/// <summary>
		/// 讓帳號目前的登入失效：更新 SecurityStamp（後台 cookie 一分鐘內失效），並撤銷前台 refresh token
		/// </summary>
		public static async Task InvalidateSessionsAsync(UserManager<ApplicationUser> userMgr, IRefreshTokenService refreshTokens,
			ApplicationUser user, string reason)
		{
			await userMgr.UpdateSecurityStampAsync(user);
			await refreshTokens.RevokeAllForUserAsync(user.Id, reason);
		}
	}
}
