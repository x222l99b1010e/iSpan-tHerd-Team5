using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.USER;
using tHerdBackend.USER.Rcl.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace tHerdBackend.USER.Rcl.Areas.USER.Controllers
{
	/// <summary>
	/// 員工管理：可改角色與密碼，只開放超級管理員
	/// </summary>
	[Area("USER")]
	[Controller]
	[Authorize(Roles = AccountGuard.SuperAdminOnly)]
	public class AdminsController : Controller
	{
		private readonly ApplicationDbContext _app;
		private readonly UserManager<ApplicationUser> _userMgr;
		private readonly RoleManager<ApplicationRole> _roleMgr;
		private readonly IRefreshTokenService _refreshTokens;
		private readonly ILogger<AdminsController> _logger;

		public AdminsController(
			ApplicationDbContext app,
			UserManager<ApplicationUser> userMgr,
			RoleManager<ApplicationRole> roleMgr,
			IRefreshTokenService refreshTokens,
			ILogger<AdminsController> logger)
		{
			_app = app;
			_userMgr = userMgr;
			_roleMgr = roleMgr;
			_refreshTokens = refreshTokens;
			_logger = logger;
		}

		public IActionResult Index() => View();

		// 角色下拉（排除 Member）
		[HttpGet]
		public async Task<IActionResult> RolesCombo()
		{
			var roles = await _roleMgr.Roles
				.Where(r => r.Name != AccountGuard.MemberRole)
				.OrderBy(r => r.Name)
				.Select(r => new { id = r.Id, name = r.Name })
				.ToListAsync();
			return Json(roles);
		}

		// 員工清單（排除只有 Member 的帳號；可依角色篩選）
		[HttpGet]
		public async Task<IActionResult> Users([FromQuery] DataTableRequest? dt, [FromQuery] string? roleId)
		{
			var draw = dt?.Draw ?? 0;
			var start = Math.Max(0, dt?.Start ?? 0);
			var length = AccountGuard.ClampPageSize(dt?.Length);
			var kw = AccountGuard.ClampSearch(string.IsNullOrWhiteSpace(dt?.Search?.Value)
				? Request.Query["search[value]"].ToString()
				: dt!.Search!.Value);

			// 有非 Member 角色的使用者
			var nonMemberRoleIds = await _roleMgr.Roles
				.Where(r => r.Name != AccountGuard.MemberRole)
				.Select(r => r.Id)
				.ToListAsync();

			var userIdsWithNonMember = _app.UserRoles
				.Where(ur => nonMemberRoleIds.Contains(ur.RoleId))
				.Select(ur => ur.UserId);

			var q = _app.Users.AsNoTracking().Where(u => userIdsWithNonMember.Contains(u.Id));

			if (!string.IsNullOrEmpty(roleId))
				q = q.Where(u => _app.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == roleId));

			var recordsTotal = await q.CountAsync();

			if (!string.IsNullOrEmpty(kw))
			{
				q = q.Where(u =>
					(u.LastName + " " + u.FirstName).Contains(kw) ||
					(u.Email ?? "").Contains(kw) ||
					(u.PhoneNumber ?? "").Contains(kw));
			}

			var recordsFiltered = await q.CountAsync();

			// 排序（以 DataTables columns[n][data] 名稱為準；沒有就 CreatedDate DESC）
			string? orderColIdxStr = Request.Query["order[0][column]"];
			bool desc = string.Equals(Request.Query["order[0][dir]"], "desc", StringComparison.OrdinalIgnoreCase);

			IOrderedQueryable<ApplicationUser> ordered;
			if (int.TryParse(orderColIdxStr, out var orderIdx))
			{
				var colDataKey = Request.Query[$"columns[{orderIdx}][data]"].ToString();
				ordered = colDataKey switch
				{
					"number" => desc ? q.OrderByDescending(u => u.UserNumberId).ThenByDescending(u => u.LastName)
									 : q.OrderBy(u => u.UserNumberId).ThenBy(u => u.LastName),
					"lastName" => desc ? q.OrderByDescending(u => u.LastName).ThenByDescending(u => u.FirstName)
									   : q.OrderBy(u => u.LastName).ThenBy(u => u.FirstName),
					"firstName" => desc ? q.OrderByDescending(u => u.FirstName) : q.OrderBy(u => u.FirstName),
					"email" => desc ? q.OrderByDescending(u => u.Email) : q.OrderBy(u => u.Email),
					"phoneNumber" => desc ? q.OrderByDescending(u => u.PhoneNumber) : q.OrderBy(u => u.PhoneNumber),
					"isActive" => desc ? q.OrderByDescending(u => u.IsActive) : q.OrderBy(u => u.IsActive),
					_ => desc ? q.OrderByDescending(u => u.CreatedDate) : q.OrderBy(u => u.CreatedDate),
				};
			}
			else
			{
				ordered = q.OrderByDescending(u => u.CreatedDate);
			}

			var page = await ordered
				.Skip(start).Take(length)
				.Select(u => new { u.Id, u.UserNumberId, u.LastName, u.FirstName, u.Email, u.PhoneNumber, u.IsActive, u.CreatedDate })
				.ToListAsync();

			var ids = page.Select(p => p.Id).ToList();

			var roles = await (from ur in _app.UserRoles
							   join r in _app.Roles on ur.RoleId equals r.Id
							   where ids.Contains(ur.UserId) && r.Name != AccountGuard.MemberRole
							   select new { ur.UserId, r.Id, r.Name })
							   .ToListAsync();

			var primaryRole = roles
				.GroupBy(x => x.UserId)
				.ToDictionary(g => g.Key, g => g.OrderBy(x => x.Name).First());

			var data = page.Select(u => new
			{
				id = u.Id,
				number = u.UserNumberId,
				lastName = u.LastName,
				firstName = u.FirstName,
				email = u.Email,
				phoneNumber = u.PhoneNumber,
				roleId = primaryRole.TryGetValue(u.Id, out var rr) ? rr.Id : null,
				roleName = primaryRole.TryGetValue(u.Id, out var rr2) ? rr2.Name : "",
				isActive = u.IsActive,
				createdDate = u.CreatedDate.ToString("yyyy-MM-dd HH:mm")
			});

			return Json(new { draw, recordsTotal, recordsFiltered, data });
		}

		// 就地編輯欄位
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> UpdateField([FromForm] string userId, [FromForm] string field, [FromForm] string? value)
		{
			var u = await FindStaffAsync(userId);
			if (u == null) return NotFound(new { ok = false, message = "找不到員工" });

			var invalidateSessions = false;
			switch (field)
			{
				case "lastName":
					if (UserProfileRules.CheckName(value, u.FirstName) is string e1) return Fail(e1);
					u.LastName = value!.Trim();
					break;
				case "firstName":
					if (UserProfileRules.CheckName(u.LastName, value) is string e2) return Fail(e2);
					u.FirstName = value!.Trim();
					break;
				case "email":
					if (UserProfileRules.CheckEmail(value) is string e3) return Fail(e3);
					SetEmail(u, value!.Trim());
					invalidateSessions = true;
					break;
				case "phoneNumber":
					if (UserProfileRules.CheckPhone(value) is string e4) return Fail(e4);
					u.PhoneNumber = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
					break;
				case "isActive":
					var active = value == "true" || value == "1" || value?.ToLowerInvariant() == "on";
					if (!active)
					{
						if (await GuardSelfOrLastSuperAdminAsync(u, "停用") is IActionResult deny) return deny;
						invalidateSessions = u.IsActive;
					}
					u.IsActive = active;
					if (u.IsActive && u.ActivationDate == null) u.ActivationDate = DateTime.UtcNow;
					break;
				default:
					return Fail("不允許的欄位");
			}

			u.RevisedDate = DateTime.UtcNow;
			var res = await _userMgr.UpdateAsync(u);
			if (!res.Succeeded) return Fail(res);

			if (invalidateSessions)
				await AccountGuard.InvalidateSessionsAsync(_userMgr, _refreshTokens, u, "staff updated");

			return Json(new { ok = true });
		}

		// 更換角色（單一主要角色；排除 Member）
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ChangeRole([FromForm] string userId, [FromForm] string roleId)
		{
			var user = await FindStaffAsync(userId);
			if (user == null) return NotFound(new { ok = false, message = "找不到員工" });

			var role = await _roleMgr.FindByIdAsync(roleId ?? "");
			if (role == null || role.Name == AccountGuard.MemberRole) return Fail("角色錯誤");

			await using var tx = await _app.Database.BeginTransactionAsync();
			var error = await ReplaceStaffRoleAsync(user, role);
			if (error != null) return error;
			await tx.CommitAsync();

			return Json(new { ok = true });
		}

		// 詳細資料（帶出目前角色）
		[HttpGet]
		public async Task<IActionResult> Details(string id)
		{
			var u = await FindStaffAsync(id, tracking: false);
			if (u == null) return NotFound();

			var roleId = await (from ur in _app.UserRoles
								join r in _app.Roles on ur.RoleId equals r.Id
								where ur.UserId == id && r.Name != AccountGuard.MemberRole
								select r.Id).FirstOrDefaultAsync();

			return Json(new
			{
				id = u.Id,
				number = u.UserNumberId,
				lastName = u.LastName,
				firstName = u.FirstName,
				email = u.Email,
				phoneNumber = u.PhoneNumber,
				gender = u.Gender,
				birthDate = u.BirthDate?.ToString("yyyy-MM-dd"),
				address = u.Address,
				isActive = u.IsActive,
				roleId
			});
		}

		// 詳細資料儲存（含角色）：資料與角色在同一個交易
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> UpdateDetails(
			[FromForm] string id,
			[FromForm] string lastName,
			[FromForm] string firstName,
			[FromForm] string email,
			[FromForm] string? phoneNumber,
			[FromForm] string? gender,
			[FromForm] DateTime? birthDate,
			[FromForm] string? address,
			[FromForm] bool isActive,
			[FromForm] string roleId)
		{
			var user = await FindStaffAsync(id);
			if (user == null) return NotFound(new { ok = false, message = "找不到員工" });

			var role = await _roleMgr.FindByIdAsync(roleId ?? "");
			if (role == null || role.Name == AccountGuard.MemberRole) return Fail("角色無效");

			if (UserProfileRules.CheckProfile(lastName, firstName, phoneNumber, address, gender, user.Gender, birthDate, TaiwanTime.Today) is string err)
				return Fail(err);
			if (UserProfileRules.CheckEmail(email) is string emailErr) return Fail(emailErr);

			if (!isActive && user.IsActive && await GuardSelfOrLastSuperAdminAsync(user, "停用") is IActionResult deny)
				return deny;

			var newEmail = email.Trim();
			var emailChanged = !string.Equals(user.Email, newEmail, StringComparison.OrdinalIgnoreCase);
			var deactivated = user.IsActive && !isActive;

			user.LastName = lastName.Trim();
			user.FirstName = firstName.Trim();
			if (!string.IsNullOrWhiteSpace(gender)) user.Gender = gender.Trim();
			user.BirthDate = birthDate;
			user.Address = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
			user.IsActive = isActive;
			SetEmail(user, newEmail);
			user.PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();
			user.RevisedDate = DateTime.UtcNow;

			await using var tx = await _app.Database.BeginTransactionAsync();

			var res = await _userMgr.UpdateAsync(user);
			if (!res.Succeeded) return Fail(res);

			var roleError = await ReplaceStaffRoleAsync(user, role);
			if (roleError != null) return roleError;

			await tx.CommitAsync();

			if (emailChanged || deactivated)
				await AccountGuard.InvalidateSessionsAsync(_userMgr, _refreshTokens, user, "staff updated");

			return Json(new { ok = true });
		}

		// 刪除員工（不能刪自己、不能刪最後一位超級管理員）
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete([FromForm] string userId)
		{
			var user = await FindStaffAsync(userId);
			if (user == null) return NotFound(new { ok = false, message = "找不到員工" });

			if (await GuardSelfOrLastSuperAdminAsync(user, "刪除") is IActionResult deny) return deny;

			await _refreshTokens.RevokeAllForUserAsync(user.Id, "staff deleted");
			var res = await _userMgr.DeleteAsync(user);
			if (!res.Succeeded) return Fail(res);

			return Json(new { ok = true });
		}

		// 新增員工：產生一次性的隨機密碼，只在回應中顯示一次，由管理員轉交
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Create([FromForm] string email,
												[FromForm] string lastName,
												[FromForm] string firstName,
												[FromForm] string roleId,
												[FromForm] string? phone)
		{
			if (UserProfileRules.CheckEmail(email) is string e1) return Fail(e1);
			if (UserProfileRules.CheckName(lastName, firstName) is string e2) return Fail(e2);
			if (UserProfileRules.CheckPhone(phone) is string e3) return Fail(e3);

			var role = await _roleMgr.FindByIdAsync(roleId ?? "");
			if (role == null || role.Name == AccountGuard.MemberRole) return Fail("角色錯誤");

			var trimmedEmail = email.Trim();
			if (await _userMgr.FindByEmailAsync(trimmedEmail) != null) return Fail("Email 已存在");

			var user = new ApplicationUser
			{
				Id = Guid.NewGuid().ToString(),
				UserNumberId = 0, // 由資料庫序列產生
				LastName = lastName.Trim(),
				FirstName = firstName.Trim(),
				PhoneNumber = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim(),
				Gender = "N/A", // 資料庫欄位 NOT NULL
				IsActive = true,
				CreatedDate = DateTime.UtcNow,
				ActivationDate = DateTime.UtcNow,
				EmailConfirmed = true,
				SecurityStamp = Guid.NewGuid().ToString()
			};
			SetEmail(user, trimmedEmail);

			var tempPassword = GenerateMailPassword.GenerateTempPassword(12);

			await using var tx = await _app.Database.BeginTransactionAsync();
			var createRes = await _userMgr.CreateAsync(user, tempPassword);
			if (!createRes.Succeeded) return Fail(createRes);

			var addRoleRes = await _userMgr.AddToRoleAsync(user, role.Name!);
			if (!addRoleRes.Succeeded) return Fail(addRoleRes);
			await tx.CommitAsync();

			return Json(new { ok = true, tempPassword });
		}

		// 管理員設定員工新密碼（Identity 密碼規則：至少 8 碼、含大小寫、數字與符號）
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ChangePassword([FromForm] string userId, [FromForm] string newPassword)
		{
			if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length > 100)
				return Fail("請輸入新密碼（最多 100 字）");

			var user = await FindStaffAsync(userId);
			if (user == null) return NotFound(new { ok = false, message = "找不到員工" });

			var token = await _userMgr.GeneratePasswordResetTokenAsync(user);
			var res = await _userMgr.ResetPasswordAsync(user, token, newPassword); // 會更新 SecurityStamp
			if (!res.Succeeded) return Fail(res);

			await _refreshTokens.RevokeAllForUserAsync(user.Id, "password changed by admin");
			return Json(new { ok = true });
		}

		// ===== helpers =====

		/// <summary>只找員工（至少有一個 Member 以外的角色）</summary>
		private async Task<ApplicationUser?> FindStaffAsync(string? userId, bool tracking = true)
		{
			if (string.IsNullOrWhiteSpace(userId)) return null;
			var isStaff = await (from ur in _app.UserRoles
								 join r in _app.Roles on ur.RoleId equals r.Id
								 where ur.UserId == userId && r.Name != AccountGuard.MemberRole
								 select ur).AnyAsync();
			if (!isStaff) return null;
			var users = tracking ? _app.Users : _app.Users.AsNoTracking();
			return await users.FirstOrDefaultAsync(u => u.Id == userId);
		}

		/// <summary>不能對自己做；也不能讓系統沒有啟用中的超級管理員</summary>
		private async Task<IActionResult?> GuardSelfOrLastSuperAdminAsync(ApplicationUser target, string action)
		{
			if (target.Id == _userMgr.GetUserId(User))
				return Fail($"不能{action}自己的帳號");
			if (await AccountGuard.IsLastActiveSuperAdminAsync(_app, target.Id))
				return Fail($"這是最後一位啟用中的超級管理員，不能{action}");
			return null;
		}

		/// <summary>把員工角色換成指定角色（保留 Member）；換掉超級管理員時套用同樣的保護</summary>
		private async Task<IActionResult?> ReplaceStaffRoleAsync(ApplicationUser user, ApplicationRole role)
		{
			var currRoleIds = await _app.UserRoles.Where(ur => ur.UserId == user.Id).Select(ur => ur.RoleId).ToListAsync();
			var current = await _roleMgr.Roles.Where(r => currRoleIds.Contains(r.Id) && r.Name != AccountGuard.MemberRole)
											  .Select(r => r.Name!).ToListAsync();

			if (current.Count == 1 && current[0] == role.Name) return null; // 沒變

			if (current.Contains(AccountGuard.SuperAdminRole) && role.Name != AccountGuard.SuperAdminRole
				&& await GuardSelfOrLastSuperAdminAsync(user, "移除超級管理員角色") is IActionResult deny)
				return deny;

			if (current.Count > 0)
			{
				var rm = await _userMgr.RemoveFromRolesAsync(user, current);
				if (!rm.Succeeded) return Fail(rm);
			}

			var addRes = await _userMgr.AddToRoleAsync(user, role.Name!);
			if (!addRes.Succeeded) return Fail(addRes);

			// 角色寫在登入 cookie 裡，換角色後讓舊登入失效
			await AccountGuard.InvalidateSessionsAsync(_userMgr, _refreshTokens, user, "role changed");
			return null;
		}

		private void SetEmail(ApplicationUser user, string email)
		{
			user.Email = email;
			user.UserName = email;
			user.NormalizedEmail = _userMgr.NormalizeEmail(email);
			user.NormalizedUserName = _userMgr.NormalizeName(email);
		}

		private BadRequestObjectResult Fail(string message) => BadRequest(new { ok = false, message });

		private BadRequestObjectResult Fail(IdentityResult result)
		{
			_logger.LogWarning("員工帳號更新失敗：{Errors}", string.Join("; ", result.Errors.Select(e => e.Code)));
			return BadRequest(new { ok = false, message = string.Join("；", result.Errors.Select(e => e.Description)) });
		}
	}
}
