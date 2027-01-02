using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.USER
{
	public class StaffAdminService : IStaffAdminService
	{
		private readonly tHerdDBContext _db;
		private readonly ApplicationDbContext _app;
		private readonly UserManager<ApplicationUser> _users;
		private readonly RoleManager<ApplicationRole> _roles;
		private readonly AccountEditor _editor;
		private readonly ICurrentUser _me;
		private readonly ILogger<StaffAdminService> _logger;

		public StaffAdminService(tHerdDBContext db, ApplicationDbContext app, UserManager<ApplicationUser> users,
			RoleManager<ApplicationRole> roles, AccountEditor editor, ICurrentUser me, ILogger<StaffAdminService> logger)
		{
			_db = db;
			_app = app;
			_users = users;
			_roles = roles;
			_editor = editor;
			_me = me;
			_logger = logger;
		}

		public async Task<List<RoleOptionDto>> GetRolesAsync(CancellationToken ct = default)
		{
			var roles = await _db.AspNetRoles.AsNoTracking()
				.Where(r => r.Name != RoleNames.Member)
				.OrderBy(r => r.Name)
				.Select(r => new { r.Id, r.Name, HasModules = r.UserRoleModules.Any() })
				.ToListAsync(ct);
			return roles.ConvertAll(r => new RoleOptionDto(r.Id, r.HasModules || r.Name == RoleNames.SuperAdmin ? r.Name : $"{r.Name}（未設定模組）"));
		}

		public async Task<(int Total, int Filtered, List<AccountRowDto> Rows)> GetListAsync(StaffFilterDto filter, ListQuery list, CancellationToken ct = default)
		{
			var staff = _db.AspNetUsers.AsNoTracking().Staff();
			var total = await staff.CountAsync(ct);

			if (!string.IsNullOrEmpty(filter.RoleId)) staff = staff.Where(u => u.Roles.Any(r => r.Id == filter.RoleId));
			staff = staff.Search(filter.Keyword);
			var filtered = await staff.CountAsync(ct);

			var rows = await staff.SortBy(list).ToRowsAsync(list, ct);
			var ids = rows.ConvertAll(r => r.Id);
			var roles = await _db.AspNetUsers.AsNoTracking()
				.Where(u => ids.Contains(u.Id))
				.SelectMany(u => u.Roles, (u, role) => new { UserId = u.Id, Role = role })
				.ToListAsync(ct);
			var rolesOf = roles.ToLookup(r => r.UserId, r => r.Role);
			foreach (var row in rows) row.RoleId = Primary(rolesOf[row.Id], r => r.Name)?.Id;
			return (total, filtered, rows);
		}

		public async Task<StaffEditDto?> GetFormAsync(string? id, CancellationToken ct = default)
		{
			var form = new StaffEditDto { Roles = await GetRolesAsync(ct) };
			if (string.IsNullOrEmpty(id)) return form;

			var user = await _db.AspNetUsers.AsNoTracking().Staff().Include(u => u.Roles).FirstOrDefaultAsync(u => u.Id == id, ct);
			if (user == null) return null;
			form.Fill(user);
			form.RoleId = Primary(user.Roles, r => r.Name)?.Id;
			form.TwoFactorEnabled = user.TwoFactorEnabled;
			form.IsMe = user.Id == _me.Id;
			return form;
		}

		public async Task<string> CreateAsync(StaffEditDto form, CancellationToken ct = default)
		{
			var role = await FindRoleAsync(form.RoleId);
			return await _editor.CreateAsync(form, role.Name!, ct);
		}

		public Task UpdateAsync(StaffEditDto form, CancellationToken ct = default)
			=> GuardedAsync(async () =>
			{
				var user = await FindAsync(form.Id);
				AccountEditor.EnsureVersion(user, form.Version);
				var role = await FindRoleAsync(form.RoleId);
				await GuardActiveAsync(user, form.IsActive);

				var emailChanged = AccountEditor.Apply(user, form);
				var deactivated = AccountEditor.ApplyActive(user, form.IsActive);
				await _editor.SaveAsync(user, deactivated ? "修改詳細資料並停用" : "修改詳細資料");
				await ReplaceRoleAsync(user, role);
				if (emailChanged) await _editor.ChangeLoginAsync(user, "staff updated");
				else if (deactivated) await _editor.SignOutAsync(user, "staff updated");
			}, ct);

		public Task UpdateFieldAsync(string? id, string? field, string? value, CancellationToken ct = default)
			=> GuardedAsync(async () =>
			{
				var user = await FindAsync(id);
				var emailChanged = AccountEditor.ApplyField(user, field, value);
				await _editor.SaveAsync(user, $"修改 {field}");
				if (emailChanged) await _editor.ChangeLoginAsync(user, "staff updated");
			}, ct);

		public Task SetActiveAsync(string? id, bool isActive, CancellationToken ct = default)
			=> GuardedAsync(async () =>
			{
				var user = await FindAsync(id);
				await GuardActiveAsync(user, isActive);
				var deactivated = AccountEditor.ApplyActive(user, isActive);
				await _editor.SaveAsync(user, isActive ? "啟用" : "停用");
				if (deactivated) await _editor.SignOutAsync(user, "staff deactivated");
			}, ct);

		public Task ChangeRoleAsync(string? id, string? roleId, CancellationToken ct = default)
			=> GuardedAsync(async () => await ReplaceRoleAsync(await FindAsync(id), await FindRoleAsync(roleId)), ct);

		/// <summary>對方登入後要先換成自己的密碼</summary>
		public Task ChangePasswordAsync(string? id, string password, CancellationToken ct = default)
			=> _app.InTransactionAsync(async () =>
			{
				var user = await FindOtherAsync(id);
				await _editor.SetPasswordAsync(user, password);
				await _users.MarkHandedPasswordAsync(user);
				return true;
			}, ct);

		public Task ResetTwoFactorAsync(string? id, CancellationToken ct = default)
			=> _app.InTransactionAsync(async () =>
			{
				var user = await FindOtherAsync(id);
				if (!user.TwoFactorEnabled) throw new UserFacingException("這位員工沒有啟用兩步驟驗證");
				await _editor.CloseTwoFactorAsync(user);
				return true;
			}, ct);

		private async Task<ApplicationUser> FindAsync(string? id)
		{
			var user = string.IsNullOrEmpty(id) ? null : await _users.FindByIdAsync(id);
			if (user == null || !RoleNames.IsStaff(await _users.GetRolesAsync(user)))
				throw new UserFacingException("找不到這位員工，請重新整理");
			return user;
		}

		/// <summary>自己的密碼和兩步驟驗證在「個人資料」改，那裡要先輸入目前密碼；這裡不用，不能拿來繞過</summary>
		private async Task<ApplicationUser> FindOtherAsync(string? id)
		{
			if (id == _me.Id) throw new UserFacingException("自己的密碼和兩步驟驗證請到「個人資料」修改");
			return await FindAsync(id);
		}

		private async Task<ApplicationRole> FindRoleAsync(string? id)
		{
			var role = string.IsNullOrEmpty(id) ? null : await _roles.FindByIdAsync(id);
			if (role == null || role.Name == RoleNames.Member) throw new UserFacingException("請選擇角色", nameof(StaffEditDto.RoleId));
			return role;
		}

		/// <summary>有多個員工角色時，畫面顯示哪一個：超級管理員優先，其餘依名稱</summary>
		private static T? Primary<T>(IEnumerable<T> roles, Func<T, string?> nameOf) where T : class
			=> roles.Where(r => nameOf(r) != RoleNames.Member)
				.OrderByDescending(r => nameOf(r) == RoleNames.SuperAdmin)
				.ThenBy(nameOf, StringComparer.Ordinal)
				.FirstOrDefault();

		/// <summary>
		/// 會動到「誰是啟用中的超級管理員」的動作都在 Serializable 交易裡做，兩位超級管理員同時互相停用才擋得住。
		/// 兩個人剛好同時改時資料庫會取消其中一個，請他重試
		/// </summary>
		private async Task GuardedAsync(Func<Task> work, CancellationToken ct)
		{
			try
			{
				await _app.InTransactionAsync(async () => { await work(); return true; }, ct, IsolationLevel.Serializable);
			}
			catch (Exception ex) when (SqlErrors.IsDeadlock(ex))
			{
				_logger.LogWarning(ex, "員工資料同時被修改，這次的修改已取消");
				throw new UserFacingException("剛好有其他人也在修改員工資料，請再試一次");
			}
		}

		/// <summary>不能對自己做；也不能讓系統沒有啟用中的超級管理員</summary>
		private async Task GuardAsync(ApplicationUser target, string selfMessage, string lastMessage)
		{
			if (target.Id == _me.Id) throw new UserFacingException(selfMessage);

			var activeSuperAdmins = await (from userRole in _app.UserRoles
										   join role in _app.Roles on userRole.RoleId equals role.Id
										   join user in _app.Users on userRole.UserId equals user.Id
										   where role.Name == RoleNames.SuperAdmin && user.IsActive
										   select user.Id).Take(2).ToListAsync();
			if (activeSuperAdmins.Count == 1 && activeSuperAdmins[0] == target.Id)
				throw new UserFacingException(lastMessage);
		}

		private async Task GuardActiveAsync(ApplicationUser target, bool isActive)
		{
			if (target.IsActive && !isActive)
				await GuardAsync(target, "不能停用自己的帳號", "這是最後一位啟用中的超級管理員，不能停用");
		}

		/// <summary>換成指定的員工角色（保留 Member）。角色寫在登入 cookie 裡，換了之後讓舊的登入失效</summary>
		private async Task ReplaceRoleAsync(ApplicationUser user, ApplicationRole role)
		{
			var current = (await _users.GetRolesAsync(user)).Where(r => r != RoleNames.Member).ToList();

			// 選的就是畫面上顯示的那個角色：沒有要換，不動角色也不登出
			var previous = Primary(current, name => name);
			if (previous == role.Name) return;

			if (current.Contains(RoleNames.SuperAdmin))
				await GuardAsync(user, "不能移除自己的超級管理員角色", "這是最後一位啟用中的超級管理員，不能改成別的角色");
			if (current.Count > 0) AccountEditor.Ensure(await _users.RemoveFromRolesAsync(user, current));
			AccountEditor.Ensure(await _users.AddToRoleAsync(user, role.Name!));
			await _editor.SignOutAsync(user, "role changed");
			_editor.Log(user, $"角色由 {previous} 改為 {role.Name}");
		}
	}
}
