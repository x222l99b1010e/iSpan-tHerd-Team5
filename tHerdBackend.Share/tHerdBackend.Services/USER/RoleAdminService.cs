using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.USER
{
	public class RoleAdminService : IRoleAdminService
	{
		private readonly tHerdDBContext _db;
		private readonly RoleManager<ApplicationRole> _roles;
		private readonly ICurrentUser _me;
		private readonly ILogger<RoleAdminService> _logger;

		public RoleAdminService(tHerdDBContext db, RoleManager<ApplicationRole> roles, ICurrentUser me, ILogger<RoleAdminService> logger)
		{
			_db = db;
			_roles = roles;
			_me = me;
			_logger = logger;
		}

		public async Task<(int Total, int Filtered, List<RoleRowDto> Rows)> GetListAsync(ListQuery list, CancellationToken ct = default)
		{
			var roles = _db.AspNetRoles.AsNoTracking().Where(r => r.Name != RoleNames.Member);
			var total = await roles.CountAsync(ct);
			if (list.Keyword is { } keyword)
				roles = roles.Where(r => r.Name.Contains(keyword) || (r.Description ?? "").Contains(keyword));
			var filtered = await roles.CountAsync(ct);

			var ordered = list.SortBy switch
			{
				"name" => roles.Sort(r => r.Name, list.Descending),
				"description" => roles.Sort(r => r.Description, list.Descending),
				_ => roles.Sort(r => r.CreatedDate, list.Descending || list.SortBy == null)
			};
			var rows = await ordered.ThenBy(r => r.Id)
				.Skip(list.Start).Take(list.Length)
				.Select(r => new RoleRowDto
				{
					Id = r.Id,
					Name = r.Name,
					Description = r.Description,
					CreatedDate = r.CreatedDate,
					ModuleCount = r.UserRoleModules.Count,
					IsSuperAdmin = r.Name == RoleNames.SuperAdmin
				})
				.ToListAsync(ct);
			return (total, filtered, rows);
		}

		public async Task CreateAsync(RoleEditDto form)
		{
			var role = new ApplicationRole
			{
				Name = form.Name!.Trim(),
				Description = string.IsNullOrWhiteSpace(form.Description) ? null : form.Description.Trim(),
				CreatedDate = TaiwanTime.Now,
				Creator = _me.UserNumberId
			};
			AccountEditor.Ensure(await _roles.CreateAsync(role));
			Log(role, "新增");
		}

		public async Task DeleteAsync(string? id, CancellationToken ct = default)
		{
			var role = await FindEditableAsync(id);
			if (await _db.AspNetUsers.AnyAsync(u => u.Roles.Any(r => r.Id == role.Id), ct))
				throw new UserFacingException($"還有員工屬於「{role.Name}」，請先到員工管理換成別的角色");

			// 角色的模組設定（USER_RoleModule）在資料庫設了連帶刪除
			AccountEditor.Ensure(await _roles.DeleteAsync(role));
			Log(role, "刪除");
		}

		public async Task<RoleModulesDto?> GetModulesAsync(string? id, CancellationToken ct = default)
		{
			if (!await _db.AspNetRoles.AnyAsync(r => r.Id == id, ct)) return null;
			return new RoleModulesDto
			{
				RoleId = id,
				Modules = await _db.UserRoleModules.AsNoTracking().Where(x => x.AdminRoleId == id).Select(x => x.ModuleId).ToListAsync(ct),
				Options = await Modules().OrderBy(c => c.CodeNo).Select(c => new RoleModuleOptionDto(c.CodeNo, c.CodeDesc)).ToListAsync(ct)
			};
		}

		public async Task SaveModulesAsync(RoleModulesDto form, CancellationToken ct = default)
		{
			var role = await FindEditableAsync(form.RoleId);
			var known = await Modules().Select(c => c.CodeNo).ToListAsync(ct);
			var selected = form.Modules.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
			if (selected.Except(known, StringComparer.OrdinalIgnoreCase).Any()) throw new UserFacingException("有不存在的模組，請重新整理");

			var current = await _db.UserRoleModules.Where(x => x.AdminRoleId == role.Id).ToListAsync(ct);
			var removed = current.Where(x => !selected.Contains(x.ModuleId, StringComparer.OrdinalIgnoreCase)).ToList();
			var added = selected.Except(current.Select(x => x.ModuleId), StringComparer.OrdinalIgnoreCase).ToList();

			_db.UserRoleModules.RemoveRange(removed);
			_db.UserRoleModules.AddRange(added.Select(module => new UserRoleModule
			{
				AdminRoleId = role.Id,
				ModuleId = module,
				Creator = _me.UserNumberId,
				CreatedDate = TaiwanTime.Now
			}));
			await _db.SaveChangesAsync(ct);
			ModuleAccessService.Invalidate();

			Log(role, $"模組權限加入 [{string.Join(",", added)}]、移除 [{string.Join(",", removed.Select(x => x.ModuleId))}]");
		}

		/// <summary>超級管理員不受模組限制、Member 是前台會員，兩個都不能刪也不能改模組</summary>
		private async Task<ApplicationRole> FindEditableAsync(string? id)
		{
			var role = (string.IsNullOrEmpty(id) ? null : await _roles.FindByIdAsync(id))
				?? throw new UserFacingException("找不到這個角色，請重新整理");
			if (role.Name is RoleNames.SuperAdmin or RoleNames.Member)
				throw new UserFacingException($"「{role.Name}」是系統角色，不能修改或刪除");
			return role;
		}

		// CodeId 00 是代碼表自己的標題列，01 才是模組
		private IQueryable<SysCode> Modules()
			=> _db.SysCodes.AsNoTracking().Where(c => c.ModuleId == "SYS" && c.CodeId == "01" && c.IsActive);

		private void Log(ApplicationRole role, string action)
			=> _logger.LogInformation("角色與權限：{Operator} 對 {Role} {Action}", _me.UserNumberId, role.Name, action);
	}
}
