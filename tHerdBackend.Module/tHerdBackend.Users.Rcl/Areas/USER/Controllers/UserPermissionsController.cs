using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.Models;
using tHerdBackend.USER.Rcl.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace tHerdBackend.USER.Rcl.Areas.USER.Controllers
{
	/// <summary>
	/// 角色與模組權限：只開放超級管理員
	/// </summary>
	[Area("USER")]
	[Controller]
	[Authorize(Roles = AccountGuard.SuperAdminOnly)]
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

		public IActionResult Index() => View();

		// DataTables 角色清單（排除 Member）
		[HttpGet]
		public async Task<IActionResult> Roles([FromQuery] DataTableRequest? dt)
		{
			var draw = dt?.Draw ?? 0;
			var start = Math.Max(0, dt?.Start ?? 0);
			var length = AccountGuard.ClampPageSize(dt?.Length);
			var kw = AccountGuard.ClampSearch(string.IsNullOrWhiteSpace(dt?.Search?.Value)
				? Request.Query["search[value]"].ToString()
				: dt!.Search!.Value);

			// 來源：Identity Roles（排除 Member）
			var q = _app.Roles.AsNoTracking().Where(r => r.Name != "Member");
			var recordsTotal = await q.CountAsync();

			if (!string.IsNullOrEmpty(kw))
				q = q.Where(r => r.Name!.Contains(kw) || (r.Description ?? "").Contains(kw));

			var recordsFiltered = await q.CountAsync();

			// ---- 排序 fallback（優先用 columns[x][data] 名稱）----
			// DataTables 會送：order[0][column]=<idx>、order[0][dir]=asc/desc、columns[idx][data]=<欄位名>
			string? orderColIdxStr = Request.Query["order[0][column]"];
			string? orderDir = Request.Query["order[0][dir]"];
			bool desc = string.Equals(orderDir, "desc", StringComparison.OrdinalIgnoreCase);

			IOrderedQueryable<ApplicationRole> ordered;
			if (int.TryParse(orderColIdxStr, out var orderIdx))
			{
				var colDataKey = Request.Query[$"columns[{orderIdx}][data]"].ToString(); // e.g. "name" / "description" / "createdDate"
				ordered = colDataKey switch
				{
					"name" => (desc ? q.OrderByDescending(r => r.Name) : q.OrderBy(r => r.Name)),
					"description" => (desc ? q.OrderByDescending(r => r.Description) : q.OrderBy(r => r.Description)),
					"createdDate" => (desc ? q.OrderByDescending(r => r.CreatedDate) : q.OrderBy(r => r.CreatedDate)),
					_ => q.OrderByDescending(r => r.CreatedDate)
				};
			}
			else
			{
				// 如果沒有帶排序參數，就用預設：建立時間 DESC
				ordered = q.OrderByDescending(r => r.CreatedDate);
			}

			// 先把頁面資料拉出來（只用 _app）
			var page = await ordered
				.Skip(start).Take(length)
				.Select(r => new { r.Id, r.Name, r.Description, r.CreatedDate })
				.ToListAsync();

			// 再用 _db 算該頁面角色的 moduleCount（獨立查詢，不混 DbContext）
			var roleIds = page.Select(p => p.Id).ToList();
			var moduleCounts = await _db.UserRoleModules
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
				moduleCount = moduleCounts.TryGetValue(r.Id, out var c) ? c : 0
			});

			return Json(new { draw, recordsTotal, recordsFiltered, data });
		}
		// 新增角色
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> CreateRole([FromForm] string name, [FromForm] string? description)
		{
			if (string.IsNullOrWhiteSpace(name))
				return BadRequest(new { ok = false, message = "角色名稱必填" });
			if (name.Trim().Length > MaxRoleNameLength)
				return BadRequest(new { ok = false, message = $"角色名稱最多 {MaxRoleNameLength} 字" });
			if (description != null && description.Trim().Length > MaxRoleDescriptionLength)
				return BadRequest(new { ok = false, message = $"描述最多 {MaxRoleDescriptionLength} 字" });

			if (await _roleMgr.RoleExistsAsync(name.Trim()))
				return BadRequest(new { ok = false, message = "角色名稱已存在" });

			var role = new ApplicationRole
			{
				Name = name.Trim(),
				Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
				CreatedDate = DateTime.UtcNow,
				Creator = _me.UserNumberId
			};
			var res = await _roleMgr.CreateAsync(role);
			if (!res.Succeeded)
				return BadRequest(new { ok = false, message = string.Join("; ", res.Errors.Select(e => e.Description)) });

			return Json(new { ok = true });
		}

		// 刪除角色（保護 Member；有使用者時不允許）
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> DeleteRole([FromForm] string roleId)
		{
			var role = await _roleMgr.FindByIdAsync(roleId);
			if (role == null) return NotFound(new { ok = false, message = "角色不存在" });
			if (string.Equals(role.Name, AccountGuard.MemberRole, StringComparison.OrdinalIgnoreCase)
				|| role.Name == AccountGuard.SuperAdminRole)
				return BadRequest(new { ok = false, message = $"不可刪除系統角色 {role.Name}" });

			var hasUsers = await _app.UserRoles.AnyAsync(ur => ur.RoleId == roleId);
			if (hasUsers)
				return BadRequest(new { ok = false, message = "已有使用者屬於此角色，請先移除" });

			// 角色 × 模組對應（USER_RoleModule）在資料庫設了 ON DELETE CASCADE，刪角色時一起刪除
			var res = await _roleMgr.DeleteAsync(role);
			if (!res.Succeeded)
				return BadRequest(new { ok = false, message = string.Join("; ", res.Errors.Select(e => e.Description)) });

			return Json(new { ok = true });
		}

		// 讀取：某角色擁有哪些模組（給設定用）
		[HttpGet]
		public async Task<IActionResult> RoleModules(string roleId)
		{
			var allModules = await _db.SysCodes.AsNoTracking()
				.Where(c => c.ModuleId == "SYS" && c.IsActive)
				.OrderBy(c => c.CodeNo)
				.Select(c => new { code = c.CodeNo, name = c.CodeDesc })
				.ToListAsync();

			var owned = await _db.UserRoleModules.AsNoTracking()
				.Where(x => x.AdminRoleId == roleId)
				.Select(x => x.ModuleId).ToListAsync();

			return Json(new { all = allModules, owned });
		}

		// 儲存：角色×模組
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> SaveRoleModules([FromForm] string roleId,
												 [FromForm] List<string>? modules)
		{
			if (string.IsNullOrWhiteSpace(roleId) || await _roleMgr.FindByIdAsync(roleId) is not ApplicationRole role
				|| role.Name == AccountGuard.MemberRole)
				return BadRequest(new { ok = false, message = "找不到角色" });

			// 模組代碼只接受 SYS 模組清單裡啟用中的
			var allowed = await _db.SysCodes.AsNoTracking()
				.Where(c => c.ModuleId == "SYS" && c.IsActive)
				.Select(c => c.CodeNo)
				.ToListAsync();
			modules = (modules ?? new()).Where(m => !string.IsNullOrWhiteSpace(m)).Select(m => m.Trim())
				.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
			var unknown = modules.Where(m => !allowed.Contains(m, StringComparer.OrdinalIgnoreCase)).ToList();
			if (unknown.Count > 0)
				return BadRequest(new { ok = false, message = "有不存在的模組代碼" });

			try
			{
				using var tx = await _db.Database.BeginTransactionAsync();

				var old = _db.UserRoleModules.Where(x => x.AdminRoleId == roleId);
				_db.UserRoleModules.RemoveRange(old);

				if (modules.Count > 0)
				{
					var now = DateTime.UtcNow;
					var creator = _me.UserNumberId;
					_db.UserRoleModules.AddRange(
						modules.Select(m => new UserRoleModule
						{
							AdminRoleId = roleId,
							ModuleId = m,
							Creator = creator,
							CreatedDate = now
						}));
				}

				await _db.SaveChangesAsync();
				await tx.CommitAsync();
				ModuleAccessService.Invalidate(); // 模組權限快取立刻失效
				return Json(new { ok = true });
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "儲存角色模組失敗 RoleId={RoleId}", roleId);
				return StatusCode(500, new { ok = false, message = "儲存失敗，請稍後再試" });
			}
		}

	}
}
