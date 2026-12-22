using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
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
	/// 員工管理：可改角色與密碼，只開放超級管理員
	/// </summary>
	[Area("USER")]
	[Authorize(Roles = RoleNames.SuperAdmin)]
	public class AdminsController : Controller
	{
		private const int SqlDeadlock = 1205;

		private readonly ApplicationDbContext _app;
		private readonly tHerdDBContext _db;
		private readonly UserManager<ApplicationUser> _userMgr;
		private readonly RoleManager<ApplicationRole> _roleMgr;
		private readonly IRefreshTokenService _refreshTokens;
		private readonly ICurrentUser _me;
		private readonly ILogger<AdminsController> _logger;

		public AdminsController(
			ApplicationDbContext app,
			tHerdDBContext db,
			UserManager<ApplicationUser> userMgr,
			RoleManager<ApplicationRole> roleMgr,
			IRefreshTokenService refreshTokens,
			ICurrentUser me,
			ILogger<AdminsController> logger)
		{
			_app = app;
			_db = db;
			_userMgr = userMgr;
			_roleMgr = roleMgr;
			_refreshTokens = refreshTokens;
			_me = me;
			_logger = logger;
		}

		[HttpGet]
		public IActionResult Index() => View();

		/// <summary>角色下拉（排除 Member）；沒有模組的角色登入後什麼都不能用，名稱後面註明</summary>
		[HttpGet]
		public async Task<IActionResult> RolesCombo()
		{
			var withModules = await _db.UserRoleModules.AsNoTracking().Select(x => x.AdminRoleId).Distinct().ToListAsync();
			var roles = await _roleMgr.Roles.AsNoTracking()
				.Where(r => r.Name != RoleNames.Member)
				.OrderBy(r => r.Name)
				.Select(r => new { r.Id, r.Name })
				.ToListAsync();

			return Json(roles.Select(r => new
			{
				id = r.Id,
				name = r.Name == RoleNames.SuperAdmin || withModules.Contains(r.Id) ? r.Name : $"{r.Name}（未設定模組）"
			}));
		}

		// 員工清單（排除只有 Member 的帳號；可依角色篩選）
		[HttpGet]
		public async Task<IActionResult> Users([FromQuery] DataTableRequest? dt, [FromQuery] string? roleId)
		{
			var list = ListQuery.From(dt);

			var q = StaffOnly(_app.Users.AsNoTracking());
			if (!string.IsNullOrEmpty(roleId))
				q = q.Where(u => _app.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == roleId));

			var recordsTotal = await q.CountAsync();

			if (list.Keyword != null)
			{
				var (kw, name, number) = (list.Keyword, list.NameKeyword!, list.NumberKeyword);
				q = q.Where(u =>
					(u.LastName + u.FirstName).Contains(name) ||
					(u.Email ?? "").Contains(kw) ||
					(u.PhoneNumber ?? "").Contains(kw) ||
					u.UserNumberId == number);
			}

			var recordsFiltered = await q.CountAsync();

			var ordered = list.SortBy switch
			{
				"number" => q.Sort(u => u.UserNumberId, list.Descending),
				"lastName" => q.Sort(u => u.LastName, list.Descending).ThenBy(u => u.FirstName),
				"firstName" => q.Sort(u => u.FirstName, list.Descending),
				"email" => q.Sort(u => u.Email, list.Descending),
				"phoneNumber" => q.Sort(u => u.PhoneNumber, list.Descending),
				"isActive" => q.Sort(u => u.IsActive, list.Descending),
				"createdDate" => q.Sort(u => u.CreatedDate, list.Descending),
				_ => q.OrderByDescending(u => u.CreatedDate)
			};

			var page = await ordered.ThenBy(u => u.UserNumberId)
				.Skip(list.Start).Take(list.Length)
				.Select(u => new { u.Id, u.UserNumberId, u.LastName, u.FirstName, u.Email, u.PhoneNumber, u.IsActive, u.CreatedDate })
				.ToListAsync();

			var ids = page.Select(p => p.Id).ToList();
			var roles = await (from ur in _app.UserRoles
							   join r in _app.Roles on ur.RoleId equals r.Id
							   where ids.Contains(ur.UserId) && r.Name != RoleNames.Member
							   select new { ur.UserId, r.Id, r.Name })
							   .ToListAsync();
			var primaryRole = roles.GroupBy(x => x.UserId).ToDictionary(g => g.Key, g =>
			{
				var name = AccountGuard.PrimaryRole(g.Select(x => x.Name));
				return g.First(x => x.Name == name).Id;
			});

			var data = page.Select(u => new
			{
				id = u.Id,
				number = u.UserNumberId,
				lastName = u.LastName,
				firstName = u.FirstName,
				email = u.Email,
				phoneNumber = u.PhoneNumber,
				roleId = primaryRole.GetValueOrDefault(u.Id),
				isActive = u.IsActive,
				createdDate = u.CreatedDate.ToString("yyyy-MM-dd HH:mm")
			});

			return Json(new { draw = list.Draw, recordsTotal, recordsFiltered, data });
		}

		// 就地編輯欄位
		[HttpPost]
		public Task<IActionResult> UpdateField([FromForm] string userId, [FromForm] string field, [FromForm] string? value)
			=> InGuardedTransactionAsync(async tx =>
			{
				var user = await FindStaffAsync(userId);
				if (user == null) return StaffNotFound();

				var invalidateSessions = false;
				switch (field)
				{
					case "lastName":
						if (UserProfileRules.CheckName(value, user.FirstName) is string lastNameError) return Fail(lastNameError);
						user.LastName = value!.Trim();
						break;
					case "firstName":
						if (UserProfileRules.CheckName(user.LastName, value) is string firstNameError) return Fail(firstNameError);
						user.FirstName = value!.Trim();
						break;
					case "email":
						if (UserProfileRules.CheckEmail(value) is string emailError) return Fail(emailError);
						invalidateSessions = SetEmail(user, value!.Trim());
						break;
					case "phoneNumber":
						if (UserProfileRules.CheckPhone(value) is string phoneError) return Fail(phoneError);
						user.PhoneNumber = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
						break;
					case "isActive":
						var active = value == "true";
						if (!active && await GuardSelfOrLastSuperAdminAsync(user, "停用") is IActionResult deny) return deny;
						invalidateSessions = user.IsActive && !active;
						user.IsActive = active;
						if (active) user.ActivationDate ??= TaiwanTime.Now;
						break;
					default:
						return Fail("不允許的欄位");
				}

				if (await SaveAsync(user) is IActionResult failed) return failed;
				if (invalidateSessions)
					await AccountGuard.InvalidateSessionsAsync(_userMgr, _refreshTokens, user, "staff updated");
				await tx.CommitAsync();

				Audit($"修改 {field}", user);
				return Json(new { ok = true });
			});

		// 更換角色（單一主要角色；排除 Member）
		[HttpPost]
		public Task<IActionResult> ChangeRole([FromForm] string userId, [FromForm] string roleId)
			=> InGuardedTransactionAsync(async tx =>
			{
				var user = await FindStaffAsync(userId);
				if (user == null) return StaffNotFound();

				var role = await _roleMgr.FindByIdAsync(roleId ?? "");
				if (role == null || role.Name == RoleNames.Member) return Fail("角色錯誤");

				if (await ReplaceStaffRoleAsync(user, role) is IActionResult failed) return failed;
				await tx.CommitAsync();
				return Json(new { ok = true });
			});

		// 詳細資料（帶出目前角色）
		[HttpGet]
		public async Task<IActionResult> Details(string id)
		{
			var u = await FindStaffAsync(id, tracking: false);
			if (u == null) return NotFound();

			var roles = await (from ur in _app.UserRoles
							   join r in _app.Roles on ur.RoleId equals r.Id
							   where ur.UserId == id && r.Name != RoleNames.Member
							   select new { r.Id, r.Name }).ToListAsync();
			var primaryName = AccountGuard.PrimaryRole(roles.Select(r => r.Name));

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
				twoFactorEnabled = u.TwoFactorEnabled,
				roleId = roles.FirstOrDefault(r => r.Name == primaryName)?.Id,
				version = u.ConcurrencyStamp
			});
		}

		// 詳細資料儲存（含角色）：資料與角色在同一個交易
		[HttpPost]
		public Task<IActionResult> UpdateDetails(
			[FromForm] string id,
			[FromForm] string? version,
			[FromForm] string lastName,
			[FromForm] string firstName,
			[FromForm] string email,
			[FromForm] string? phoneNumber,
			[FromForm] string? gender,
			[FromForm] DateTime? birthDate,
			[FromForm] string? address,
			[FromForm] bool isActive,
			[FromForm] string roleId)
			=> InGuardedTransactionAsync(async tx =>
			{
				var user = await FindStaffAsync(id);
				if (user == null) return StaffNotFound();
				if (user.ConcurrencyStamp != version)
					return Fail("這位員工的資料剛被別人改過，請關閉視窗重新開啟再修改");

				var role = await _roleMgr.FindByIdAsync(roleId ?? "");
				if (role == null || role.Name == RoleNames.Member) return Fail("請選擇角色");

				var error = UserProfileRules.CheckProfile(lastName, firstName, phoneNumber, address, gender, user.Gender, birthDate, TaiwanTime.Today)
					?? UserProfileRules.CheckEmail(email);
				if (error != null) return Fail(error);

				var deactivated = user.IsActive && !isActive;
				if (deactivated && await GuardSelfOrLastSuperAdminAsync(user, "停用") is IActionResult deny) return deny;

				user.LastName = lastName.Trim();
				user.FirstName = firstName.Trim();
				if (!string.IsNullOrWhiteSpace(gender)) user.Gender = gender.Trim();
				user.BirthDate = birthDate;
				user.Address = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
				user.IsActive = isActive;
				if (isActive) user.ActivationDate ??= TaiwanTime.Now;
				var emailChanged = SetEmail(user, email.Trim());
				user.PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();

				if (await SaveAsync(user) is IActionResult failed) return failed;
				if (await ReplaceStaffRoleAsync(user, role) is IActionResult roleFailed) return roleFailed;
				if (emailChanged || deactivated)
					await AccountGuard.InvalidateSessionsAsync(_userMgr, _refreshTokens, user, "staff updated");
				await tx.CommitAsync();

				Audit(deactivated ? "停用" : "修改詳細資料", user);
				return Json(new { ok = true });
			});

		// 新增員工：產生隨機密碼，只在回應中顯示一次，由管理員轉交
		[HttpPost]
		public async Task<IActionResult> Create([FromForm] string email,
												[FromForm] string lastName,
												[FromForm] string firstName,
												[FromForm] string roleId,
												[FromForm] string? phone)
		{
			var error = UserProfileRules.CheckEmail(email)
				?? UserProfileRules.CheckName(lastName, firstName)
				?? UserProfileRules.CheckPhone(phone);
			if (error != null) return Fail(error);

			var role = await _roleMgr.FindByIdAsync(roleId ?? "");
			if (role == null || role.Name == RoleNames.Member) return Fail("請選擇角色");

			var now = TaiwanTime.Now;
			var user = new ApplicationUser
			{
				UserNumberId = 0, // 由資料庫序列產生
				LastName = lastName.Trim(),
				FirstName = firstName.Trim(),
				PhoneNumber = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim(),
				Gender = UserProfileRules.DefaultGender,
				IsActive = true,
				CreatedDate = now,
				ActivationDate = now,
				EmailConfirmed = true,
				Creator = _me.UserNumberId
			};
			SetEmail(user, email.Trim());

			var tempPassword = GenerateMailPassword.GenerateTempPassword(12);

			await using var tx = await _app.Database.BeginTransactionAsync();
			var createRes = await _userMgr.CreateAsync(user, tempPassword);
			if (!createRes.Succeeded) return Fail(createRes);

			var addRoleRes = await _userMgr.AddToRoleAsync(user, role.Name!);
			if (!addRoleRes.Succeeded) return Fail(addRoleRes);
			await tx.CommitAsync();

			Audit($"新增員工（角色 {role.Name}）", user);
			return Json(new { ok = true, tempPassword });
		}

		// 管理員設定員工新密碼（Identity 密碼規則：至少 8 碼、含大小寫、數字與符號）
		[HttpPost]
		public async Task<IActionResult> ChangePassword([FromForm] string userId, [FromForm] string newPassword)
		{
			if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length > 100)
				return Fail("請輸入新密碼（最多 100 字）");

			var user = await FindStaffAsync(userId);
			if (user == null) return StaffNotFound();

			var token = await _userMgr.GeneratePasswordResetTokenAsync(user);
			var res = await _userMgr.ResetPasswordAsync(user, token, newPassword); // 會更新 SecurityStamp
			if (!res.Succeeded) return Fail(res);

			// 多半是忘記密碼、輸錯被鎖住才來重設，一併解除鎖定
			await _userMgr.SetLockoutEndDateAsync(user, null);
			await _userMgr.ResetAccessFailedCountAsync(user);
			await _refreshTokens.RevokeAllForUserAsync(user.Id, "password changed by admin");

			Audit("重設密碼", user);
			return Json(new { ok = true });
		}

		// 手機遺失又沒有復原碼的員工登不進來，由超級管理員關掉雙因素驗證，登入後再自己重新設定
		[HttpPost]
		public async Task<IActionResult> ResetTwoFactor([FromForm] string userId)
		{
			var user = await FindStaffAsync(userId);
			if (user == null) return StaffNotFound();
			if (!user.TwoFactorEnabled) return Fail("這位員工沒有啟用雙因素驗證");

			var res = await _userMgr.SetTwoFactorEnabledAsync(user, false);
			if (res.Succeeded) res = await _userMgr.ResetAuthenticatorKeyAsync(user);
			if (!res.Succeeded) return Fail(res);

			await AccountGuard.InvalidateSessionsAsync(_userMgr, _refreshTokens, user, "two-factor reset by admin");
			Audit("關閉雙因素驗證", user);
			return Json(new { ok = true });
		}

		private IQueryable<ApplicationUser> StaffOnly(IQueryable<ApplicationUser> users)
			=> users.Where(u => (from ur in _app.UserRoles
								 join r in _app.Roles on ur.RoleId equals r.Id
								 where ur.UserId == u.Id && r.Name != RoleNames.Member
								 select ur).Any());

		/// <summary>只找員工（至少有一個 Member 以外的角色）</summary>
		private async Task<ApplicationUser?> FindStaffAsync(string? userId, bool tracking = true)
			=> string.IsNullOrWhiteSpace(userId)
				? null
				: await StaffOnly(tracking ? _app.Users : _app.Users.AsNoTracking()).FirstOrDefaultAsync(u => u.Id == userId);

		/// <summary>
		/// 會動到「誰是啟用中的超級管理員」的動作都在 Serializable 交易裡做。
		/// 兩個人剛好同時改時資料庫會取消其中一個，請他重試
		/// </summary>
		private async Task<IActionResult> InGuardedTransactionAsync(Func<IDbContextTransaction, Task<IActionResult>> action)
		{
			try
			{
				await using var tx = await _app.Database.BeginTransactionAsync(IsolationLevel.Serializable);
				return await action(tx);
			}
			catch (Exception ex) when ((ex as SqlException ?? ex.InnerException as SqlException)?.Number == SqlDeadlock)
			{
				_logger.LogWarning(ex, "員工資料同時被修改，這次的修改已取消");
				return StatusCode(409, new { ok = false, message = "剛好有其他人也在修改員工資料，請再試一次" });
			}
		}

		/// <summary>不能對自己做；也不能讓系統沒有啟用中的超級管理員</summary>
		private async Task<IActionResult?> GuardSelfOrLastSuperAdminAsync(ApplicationUser target, string action, string? selfMessage = null)
		{
			if (target.Id == _userMgr.GetUserId(User))
				return Fail(selfMessage ?? $"不能{action}自己的帳號");
			if (await AccountGuard.IsLastActiveSuperAdminAsync(_app, target.Id))
				return Fail($"這是最後一位啟用中的超級管理員，不能{action}");
			return null;
		}

		/// <summary>把員工角色換成指定角色（保留 Member）；換掉超級管理員時套用同樣的保護</summary>
		private async Task<IActionResult?> ReplaceStaffRoleAsync(ApplicationUser user, ApplicationRole role)
		{
			var current = (await _userMgr.GetRolesAsync(user)).Where(r => r != RoleNames.Member).ToList();

			// 選的就是畫面上顯示的那個角色：沒有要換，不動角色也不登出
			var previous = AccountGuard.PrimaryRole(current);
			if (previous == role.Name) return null;

			if (current.Contains(RoleNames.SuperAdmin)
				&& await GuardSelfOrLastSuperAdminAsync(user, "移除超級管理員角色", "不能移除自己的超級管理員角色") is IActionResult deny)
				return deny;

			if (current.Count > 0)
			{
				var removed = await _userMgr.RemoveFromRolesAsync(user, current);
				if (!removed.Succeeded) return Fail(removed);
			}
			var added = await _userMgr.AddToRoleAsync(user, role.Name!);
			if (!added.Succeeded) return Fail(added);

			// 角色寫在登入 cookie 裡，換角色後讓舊登入失效
			await AccountGuard.InvalidateSessionsAsync(_userMgr, _refreshTokens, user, "role changed");
			Audit($"角色由 {previous} 改為 {role.Name}", user);
			return null;
		}

		private async Task<IActionResult?> SaveAsync(ApplicationUser user)
		{
			user.Reviser = _me.UserNumberId;
			user.RevisedDate = TaiwanTime.Now;
			var result = await _userMgr.UpdateAsync(user);
			return result.Succeeded ? null : Fail(result);
		}

		/// <summary>Email 同時是登入帳號；回傳有沒有真的改到</summary>
		private bool SetEmail(ApplicationUser user, string email)
		{
			var changed = !string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase);
			user.Email = email;
			user.UserName = email;
			user.NormalizedEmail = _userMgr.NormalizeEmail(email);
			user.NormalizedUserName = _userMgr.NormalizeName(email);
			return changed;
		}

		private void Audit(string action, ApplicationUser target)
			=> _logger.LogInformation("員工管理：{Operator} 對 {Target} {Action}", _me.UserNumberId, target.UserNumberId, action);

		private NotFoundObjectResult StaffNotFound() => NotFound(new { ok = false, message = "找不到員工" });

		private BadRequestObjectResult Fail(string message) => BadRequest(new { ok = false, message });

		private BadRequestObjectResult Fail(IdentityResult result)
		{
			_logger.LogWarning("員工帳號更新失敗：{Errors}", string.Join("; ", result.Errors.Select(e => e.Code)));
			return BadRequest(new { ok = false, message = AccountGuard.Describe(result) });
		}
	}
}
