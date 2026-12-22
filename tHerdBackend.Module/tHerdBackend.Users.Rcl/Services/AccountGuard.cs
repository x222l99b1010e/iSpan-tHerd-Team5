using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.USER.Rcl.Services
{
	/// <summary>
	/// 員工、會員、權限管理共用的角色名稱與帳號保護規則
	/// </summary>
	public static class AccountGuard
	{
		public const string SuperAdminRole = "超級管理員";
		public const string MemberAdminRole = "會員管理員";
		public const string MemberRole = "Member";

		/// <summary>只能由超級管理員操作（員工、角色、權限）</summary>
		public const string SuperAdminOnly = SuperAdminRole;
		/// <summary>會員管理：超級管理員或會員管理員</summary>
		public const string MemberManagers = SuperAdminRole + "," + MemberAdminRole;

		/// <summary>帳號有多個員工角色時，畫面顯示哪一個：超級管理員優先，其餘依名稱</summary>
		public static string? PrimaryRole(IEnumerable<string?> roleNames)
			=> roleNames.Where(n => n != null && n != MemberRole)
						.OrderByDescending(n => n == SuperAdminRole)
						.ThenBy(n => n, StringComparer.Ordinal)
						.FirstOrDefault();

		public const int MaxPageSize = 100;
		public const int MaxSearchLength = 100;

		/// <summary>DataTables 的 length 限制在 1～MaxPageSize</summary>
		public static int ClampPageSize(int? length)
			=> length is > 0 ? Math.Min(length.Value, MaxPageSize) : 10;

		/// <summary>搜尋字串去空白，超過上限就截斷</summary>
		public static string? ClampSearch(string? keyword)
		{
			var kw = keyword?.Trim();
			if (string.IsNullOrEmpty(kw)) return null;
			return kw.Length > MaxSearchLength ? kw[..MaxSearchLength] : kw;
		}

		/// <summary>帳號只有 Member 角色（沒有任何員工角色）</summary>
		public static async Task<bool> IsMemberOnlyAsync(ApplicationDbContext app, string userId)
		{
			var roleNames = await (from ur in app.UserRoles
								   join r in app.Roles on ur.RoleId equals r.Id
								   where ur.UserId == userId
								   select r.Name).ToListAsync();
			return roleNames.Count > 0 && roleNames.All(n => n == MemberRole);
		}

		/// <summary>
		/// 對這個帳號做「停用、刪除、移除超級管理員角色」後，系統就沒有啟用中的超級管理員了
		/// </summary>
		public static async Task<bool> IsLastActiveSuperAdminAsync(ApplicationDbContext app, string userId)
		{
			var superRoleId = await app.Roles.Where(r => r.Name == SuperAdminRole).Select(r => r.Id).FirstOrDefaultAsync();
			if (superRoleId == null) return false;

			var isSuper = await app.UserRoles.AnyAsync(ur => ur.UserId == userId && ur.RoleId == superRoleId);
			if (!isSuper) return false;

			var others = await (from ur in app.UserRoles
								join u in app.Users on ur.UserId equals u.Id
								where ur.RoleId == superRoleId && u.Id != userId && u.IsActive
								select u.Id).AnyAsync();
			return !others;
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
