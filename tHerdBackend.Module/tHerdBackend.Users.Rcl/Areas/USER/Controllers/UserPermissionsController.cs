using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.USER;
using tHerdBackend.USER.Rcl.Services;

namespace tHerdBackend.USER.Rcl.Areas.USER.Controllers
{
	/// <summary>
	/// 角色與模組權限：只開放超級管理員
	/// </summary>
	[Area("USER")]
	[Authorize(Roles = RoleNames.SuperAdmin)]
	public class UserPermissionsController : Controller
	{
		private const int MaxRoleNameLength = 50;
		private const int MaxRoleDescriptionLength = 100; // AspNetRoles.Description nvarchar(100)

		private readonly tHerdDBContext _db;
		private readonly ApplicationDbContext _app;
		private readonly RoleManager<ApplicationRole> _roleMgr;
		private readonly ICurrentUser _me;
		private readonly ILogger<UserPermissionsController> _logger;

		public UserPermissionsController(
			tHerdDBContext db,
			ApplicationDbContext app,
			RoleManager<ApplicationRole> roleMgr,
			ICurrentUser me,
			ILogger<UserPermissionsController> logger)
		{
			_db = db;
			_app = app;
			_roleMgr = roleMgr;
			_me = me;
			_logger = logger;
		}

		[HttpGet]
		public IActionResult Index() => View();

		// 角色清單（排除 Member）
		[HttpGet]
		public async Task<IActionResult> Roles([FromQuery] DataTableRequest? dt)
		{
			var list = ListQuery.From(dt);
			var q = _app.Roles.AsNoTracking().Where(r => r.Name != RoleNames.Member);
			var recordsTotal = await q.CountAsync();

			if (list.Keyword != null)
				q = q.Where(r => r.Name!.Contains(list.Keyword) || (r.Description ?? "").Contains(list.Keyword));

			var recordsFiltered = await q.CountAsync();

			var ordered = list.SortBy switch
			{
				"name" => q.Sort(r => r.Name, list.Descending),
				"description" => q.Sort(r => r.Description, list.Descending),
				"createdDate" => q.Sort(r => r.CreatedDate, list.Descending),
				_ => q.OrderByDescending(r => r.CreatedDate)
			};

			var page = await ordered.ThenBy(r => r.Id)
				.Skip(list.Start).Take(list.Length)
				.Select(r => new { r.Id, r.Name, r.Description, r.CreatedDate })
				.ToListAsync();

			// 角色在 Identity 的 DbContext、模組對應在業務的 DbContext，分兩次查
			var roleIds = page.Select(p => p.Id).ToList();
			var moduleCounts = await _db.UserRoleModules.AsNoTracking()
				.Where(x => roleIds.Contains(x.AdminRoleId))
				.GroupBy(x => x.AdminRoleId)
				.Select(g => new { RoleId = g.Key, Count = g.Count() })
				.ToDictionaryAsync(x => x.RoleId, x => x.Count);

			var data = page.Select(r => new
			{
				id = r.Id,
				name = r.Name,
				description = r.Description,
				createdDate = r.CreatedDate.ToString("yyyy-MM-dd HH:mm"),
				moduleCount = moduleCounts.GetValueOrDefault(r.Id),
				isSuperAdmin = r.Name == RoleNames.SuperAdmin
			});

			return Json(new { draw = list.Draw, recordsTotal, recordsFiltered, data });
		}

		// 新增角色
		[HttpPost]
		public async Task<IActionResult> CreateRole([FromForm] string name, [FromForm] string? description)
		{
			var roleName = name?.Trim();
			var roleDescription = description?.Trim();
			if (string.IsNullOrEmpty(roleName)) return Fail("角色名稱必填");
			if (roleName.Length > MaxRoleNameLength) return Fail($"角色名稱最多 {MaxRoleNameLength} 字");
			if (roleDescription?.Length > MaxRoleDescriptionLength) return Fail($"描述最多 {MaxRoleDescriptionLength} 字");

			var res = await _roleMgr.CreateAsync(new ApplicationRole
			{
				Name = roleName,
				Description = string.IsNullOrEmpty(roleDescription) ? null : roleDescription,
				CreatedDate = TaiwanTime.Now,
				Creator = _me.UserNumberId
			});
			if (!res.Succeeded) return Fail(AccountGuard.Describe(res));

			Audit("新增", roleName);
			return Json(new { ok = true });
		}

		// 刪除角色（保護系統角色；有使用者時不允許）
		[HttpPost]
		public async Task<IActionResult> DeleteRole([FromForm] string roleId)
		{
			var role = await _roleMgr.FindByIdAsync(roleId ?? "");
			if (role == null) return NotFound(new { ok = false, message = "角色不存在" });
			if (IsSystemRole(role)) return Fail($"不可刪除系統角色 {role.Name}");

			if (await _app.UserRoles.AnyAsync(ur => ur.RoleId == roleId))
				return Fail("已有使用者屬於此角色，請先移除");

			// 角色的模組對應（USER_RoleModule）在資料庫設了連帶刪除
			var res = await _roleMgr.DeleteAsync(role);
			if (!res.Succeeded) return Fail(AccountGuard.Describe(res));

			Audit("刪除", role.Name);
			return Json(new { ok = true });
		}

		// 某角色擁有哪些模組（給設定用）
		[HttpGet]
		public async Task<IActionResult> RoleModules(string roleId)
		{
			var all = await ActiveModules().OrderBy(c => c.CodeNo)
				.Select(c => new { code = c.CodeNo, name = c.CodeDesc })
				.ToListAsync();
			var owned = await _db.UserRoleModules.AsNoTracking()
				.Where(x => x.AdminRoleId == roleId)
				.Select(x => x.ModuleId).ToListAsync();

			return Json(new { all, owned });
		}

		// 儲存角色的模組
		[HttpPost]
		public async Task<IActionResult> SaveRoleModules([FromForm] string roleId, [FromForm] List<string>? modules)
		{
			var role = await _roleMgr.FindByIdAsync(roleId ?? "");
			if (role == null) return Fail("找不到角色");
			if (IsSystemRole(role)) return Fail($"系統角色 {role.Name} 的權限是固定的，不能修改");

			var allowed = await ActiveModules().Select(c => c.CodeNo).ToListAsync();
			var selected = (modules ?? new()).Select(m => m.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
			if (selected.Except(allowed, StringComparer.OrdinalIgnoreCase).Any()) return Fail("有不存在的模組代碼");

			var current = await _db.UserRoleModules.Where(x => x.AdminRoleId == roleId).ToListAsync();
			var removed = current.Where(x => !selected.Contains(x.ModuleId, StringComparer.OrdinalIgnoreCase)).ToList();
			var added = selected.Except(current.Select(x => x.ModuleId), StringComparer.OrdinalIgnoreCase).ToList();

			_db.UserRoleModules.RemoveRange(removed);
			_db.UserRoleModules.AddRange(added.Select(m => new UserRoleModule
			{
				AdminRoleId = role.Id,
				ModuleId = m,
				Creator = _me.UserNumberId,
				CreatedDate = TaiwanTime.Now
			}));
			await _db.SaveChangesAsync();
			ModuleAccessService.Invalidate();

			Audit($"模組權限加入 [{string.Join(",", added)}]、移除 [{string.Join(",", removed.Select(x => x.ModuleId))}]", role.Name);
			return Json(new { ok = true });
		}

		/// <summary>超級管理員不受模組限制、Member 是前台會員，兩個都不能刪也不能改模組</summary>
		private static bool IsSystemRole(ApplicationRole role) => role.Name is RoleNames.SuperAdmin or RoleNames.Member;

		// CodeId 00 是代碼表自己的標題列，01 才是模組
		private IQueryable<SysCode> ActiveModules()
			=> _db.SysCodes.AsNoTracking().Where(c => c.ModuleId == "SYS" && c.CodeId == "01" && c.IsActive);

		private void Audit(string action, string? role)
			=> _logger.LogInformation("角色與權限：{Operator} {Action}（角色 {Role}）", _me.UserNumberId, action, role);

		private BadRequestObjectResult Fail(string message) => BadRequest(new { ok = false, message });
	}
}
