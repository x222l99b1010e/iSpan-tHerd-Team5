using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Abstractions;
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

/// <summary>
/// 會員管理：只能操作「只有 Member 角色」的帳號；開放超級管理員與會員管理員
/// </summary>
[Area("USER")]
[Controller]
[Authorize(Roles = AccountGuard.MemberManagers)]
public class MembersController : Controller
{
	private readonly tHerdDBContext _db;
	private readonly UserManager<ApplicationUser> _userMgr;
	private readonly RoleManager<ApplicationRole> _roleMgr;
	private readonly IRefreshTokenService _refreshTokens;
	private readonly ICurrentUser _me;
	private readonly ILogger<MembersController> _logger;

	private const string DEFAULT_MEMBER_RANK = "MR001";
	private const int MaxBlockReasonLength = 100; // USER_BlockHistory.Reason nvarchar(100)
	private const int MaxBlockScopeLength = 50;   // USER_BlockHistory.Scope nvarchar(50)

	// 黑名單的開始／結束日是台灣日期，「今天」也要用台灣時間算（UTC 在早上 8 點前還是前一天）
	private static DateOnly TodayTw() => DateOnly.FromDateTime(
		TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "Taipei Standard Time"));

	public MembersController(
		tHerdDBContext db,
		UserManager<ApplicationUser> userMgr,
		RoleManager<ApplicationRole> roleMgr,
		IRefreshTokenService refreshTokens,
		ICurrentUser me,
		ILogger<MembersController> logger)
	{
		_db = db;
		_userMgr = userMgr;
		_roleMgr = roleMgr;
		_refreshTokens = refreshTokens;
		_me = me;
		_logger = logger;
	}

	public IActionResult Index() => View();

	// 會員清單（只有 Member 角色）
	[HttpGet]
	public async Task<IActionResult> Users([FromQuery] DataTableRequest? dt)
	{
		var draw = dt?.Draw ?? 0;
		var start = Math.Max(0, dt?.Start ?? 0);
		var length = AccountGuard.ClampPageSize(dt?.Length);
		var kw = AccountGuard.ClampSearch(string.IsNullOrWhiteSpace(dt?.Search?.Value)
			? Request.Query["search[value]"].ToString()
			: dt!.Search!.Value);

		var baseQ = MembersOnly(_db.AspNetUsers.AsNoTracking());
		var recordsTotal = await baseQ.CountAsync();

		if (!string.IsNullOrEmpty(kw))
		{
			baseQ = baseQ.Where(u =>
				((u.LastName ?? "") + " " + (u.FirstName ?? "")).Contains(kw) ||
				(u.Email ?? "").Contains(kw) ||
				(u.PhoneNumber ?? "").Contains(kw));
		}

		var recordsFiltered = await baseQ.CountAsync();

		// 帶出黑名單旗標（只算今天生效中的紀錄；已結束或還沒開始的不算黑名單）
		var today = TodayTw();
		IQueryable<MemberWithFlag> qWithFlag = baseQ.Select(u => new MemberWithFlag
		{
			U = u,
			HasBlack = _db.UserBlockHistories.Any(b => b.UserNumberId == u.UserNumberId
				&& b.Status == "Active" && b.StartDate <= today && (b.EndDate == null || b.EndDate >= today))
		});

		string? orderColIdxStr = Request.Query["order[0][column]"];
		bool desc = string.Equals(Request.Query["order[0][dir]"], "desc", StringComparison.OrdinalIgnoreCase);

		IOrderedQueryable<MemberWithFlag> ordered;
		if (int.TryParse(orderColIdxStr, out var orderIdx))
		{
			var colKey = Request.Query[$"columns[{orderIdx}][data]"].ToString();
			ordered = colKey switch
			{
				"number" => desc ? qWithFlag.OrderByDescending(x => x.U.UserNumberId).ThenByDescending(x => x.U.LastName)
								 : qWithFlag.OrderBy(x => x.U.UserNumberId).ThenBy(x => x.U.LastName),
				"lastName" => desc ? qWithFlag.OrderByDescending(x => x.U.LastName).ThenByDescending(x => x.U.FirstName)
								   : qWithFlag.OrderBy(x => x.U.LastName).ThenBy(x => x.U.FirstName),
				"firstName" => desc ? qWithFlag.OrderByDescending(x => x.U.FirstName) : qWithFlag.OrderBy(x => x.U.FirstName),
				"email" => desc ? qWithFlag.OrderByDescending(x => x.U.Email) : qWithFlag.OrderBy(x => x.U.Email),
				"phoneNumber" => desc ? qWithFlag.OrderByDescending(x => x.U.PhoneNumber) : qWithFlag.OrderBy(x => x.U.PhoneNumber),
				"isActive" => desc ? qWithFlag.OrderByDescending(x => x.U.IsActive) : qWithFlag.OrderBy(x => x.U.IsActive),
				"blackStatus" => desc ? qWithFlag.OrderByDescending(x => x.HasBlack) : qWithFlag.OrderBy(x => x.HasBlack),
				"createdDate" => desc ? qWithFlag.OrderByDescending(x => x.U.CreatedDate) : qWithFlag.OrderBy(x => x.U.CreatedDate),
				_ => qWithFlag.OrderByDescending(x => x.U.CreatedDate)
			};
		}
		else
		{
			ordered = qWithFlag.OrderByDescending(x => x.U.CreatedDate);
		}

		var page = await ordered
			.Skip(start).Take(length)
			.Select(x => new
			{
				x.U.Id,
				x.U.UserNumberId,
				x.U.LastName,
				x.U.FirstName,
				x.U.Email,
				x.U.PhoneNumber,
				x.U.IsActive,
				x.U.CreatedDate,
				x.HasBlack
			})
			.ToListAsync();

		var data = page.Select(u => new
		{
			id = u.Id,
			number = u.UserNumberId,
			lastName = u.LastName,
			firstName = u.FirstName,
			email = u.Email,
			phoneNumber = u.PhoneNumber,
			isActive = u.IsActive,
			blackStatus = u.HasBlack ? "黑名單" : "白名單",
			createdDate = u.CreatedDate.ToString("yyyy-MM-dd HH:mm")
		});

		return Json(new { draw, recordsTotal, recordsFiltered, data });
	}

	// 取得詳細（含等級與目前生效中的黑名單）
	[HttpGet]
	public async Task<IActionResult> Details(string id)
	{
		var u = await MembersOnly(_db.AspNetUsers.AsNoTracking()).FirstOrDefaultAsync(x => x.Id == id);
		if (u == null) return NotFound();

		// 還沒結束的紀錄（含還沒開始的）都帶出來給畫面編輯，勾選狀態才不會在存檔時把預定的紀錄結束掉；
		// isEffective 才是「今天生效中」，與列表的黑名單判斷相同
		var today = TodayTw();
		var blk = await _db.UserBlockHistories
			.Where(b => b.UserNumberId == u.UserNumberId
				&& b.Status == "Active" && (b.EndDate == null || b.EndDate >= today))
			.OrderByDescending(b => b.StartDate).ThenByDescending(b => b.BlockHistoryId)
			.FirstOrDefaultAsync();

		return Json(new
		{
			id = u.Id,
			number = u.UserNumberId,
			lastName = u.LastName,
			firstName = u.FirstName,
			email = u.Email,
			phoneNumber = u.PhoneNumber,
			gender = u.Gender ?? "N/A",
			birthDate = u.BirthDate?.ToString("yyyy-MM-dd"),
			address = u.Address,
			isActive = u.IsActive,
			rank = u.MemberRankId ?? DEFAULT_MEMBER_RANK,
			isBlacklisted = blk != null,
			isEffective = blk != null && blk.StartDate <= today,
			block = blk == null ? null : new
			{
				reason = blk.Reason,
				scope = blk.Scope,
				startDate = blk.StartDate.ToString("yyyy-MM-dd"),
				endDate = blk.EndDate?.ToString("yyyy-MM-dd"),
				status = blk.Status
			}
		});
	}

	// 儲存詳細（基本資料 + 黑名單）：全部檢查完才寫入，會員資料與黑名單同一次存檔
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
		[FromForm] bool isBlacklisted,
		[FromForm] string? block_reason,
		[FromForm] string? block_scope,
		[FromForm] DateTime? block_startDate,
		[FromForm] DateTime? block_endDate
	)
	{
		var user = await MembersOnly(_db.AspNetUsers).FirstOrDefaultAsync(x => x.Id == id);
		if (user == null) return NotFound(new { ok = false, message = "找不到會員" });

		if (UserProfileRules.CheckProfile(lastName, firstName, phoneNumber, address, gender, user.Gender, birthDate, TaiwanTime.Today) is string err)
			return Fail(err);
		if (UserProfileRules.CheckEmail(email) is string emailErr) return Fail(emailErr);

		var newEmail = email.Trim();
		var normalizedEmail = _userMgr.NormalizeEmail(newEmail);
		if (await _db.AspNetUsers.AnyAsync(u => u.NormalizedEmail == normalizedEmail && u.Id != user.Id))
			return Fail("Email 已被其他帳號使用");

		// 黑名單欄位先檢查
		var today = TodayTw();
		DateOnly blockStart = today;
		DateOnly? blockEnd = null;
		if (isBlacklisted)
		{
			if (string.IsNullOrWhiteSpace(block_reason)) return Fail("請輸入黑名單原因");
			if (block_reason.Trim().Length > MaxBlockReasonLength) return Fail($"黑名單原因最多 {MaxBlockReasonLength} 字");
			if (block_scope != null && block_scope.Trim().Length > MaxBlockScopeLength) return Fail($"黑名單範圍最多 {MaxBlockScopeLength} 字");
			blockStart = block_startDate.HasValue ? DateOnly.FromDateTime(block_startDate.Value) : today;
			blockEnd = block_endDate.HasValue ? DateOnly.FromDateTime(block_endDate.Value) : null;
			if (blockEnd.HasValue && blockEnd.Value < blockStart) return Fail("黑名單結束日不可早於開始日");
		}

		var reviser = _me.UserNumberId;
		var now = DateTime.UtcNow;
		var emailChanged = !string.Equals(user.Email, newEmail, StringComparison.OrdinalIgnoreCase);
		var deactivated = user.IsActive && !isActive;

		user.LastName = lastName.Trim();
		user.FirstName = firstName.Trim();
		if (!string.IsNullOrWhiteSpace(gender)) user.Gender = gender.Trim();
		user.BirthDate = birthDate;
		user.Address = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
		user.IsActive = isActive;
		user.Email = newEmail;
		user.UserName = newEmail;
		user.NormalizedEmail = normalizedEmail;
		user.NormalizedUserName = _userMgr.NormalizeName(newEmail);
		user.PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();
		user.RevisedDate = now;
		user.Reviser = reviser;
		user.ConcurrencyStamp = Guid.NewGuid().ToString();
		if (emailChanged || deactivated)
			user.SecurityStamp = Guid.NewGuid().ToString(); // 讓既有登入失效

		// 黑名單：勾選 => 新增或更新目前那筆；取消 => 結束所有未結束的紀錄
		if (isBlacklisted)
		{
			var hist = await _db.UserBlockHistories
				.Where(b => b.UserNumberId == user.UserNumberId && b.Status == "Active" && (b.EndDate == null || b.EndDate >= today))
				.OrderByDescending(b => b.StartDate).ThenByDescending(b => b.BlockHistoryId)
				.FirstOrDefaultAsync();

			if (hist == null)
			{
				_db.UserBlockHistories.Add(new UserBlockHistory
				{
					UserNumberId = user.UserNumberId,
					Reason = block_reason!.Trim(),
					Scope = string.IsNullOrWhiteSpace(block_scope) ? null : block_scope.Trim(),
					StartDate = blockStart,
					EndDate = blockEnd,
					Status = "Active",
					Creator = reviser,
					RevisedDate = now
				});
			}
			else
			{
				hist.Reason = block_reason!.Trim();
				hist.Scope = string.IsNullOrWhiteSpace(block_scope) ? null : block_scope.Trim();
				hist.StartDate = blockStart;
				hist.EndDate = blockEnd;
				hist.Status = "Active";
				hist.Reviser = reviser;
				hist.RevisedDate = now;
			}
		}
		else
		{
			var actives = await _db.UserBlockHistories
				.Where(b => b.UserNumberId == user.UserNumberId && (b.EndDate == null || b.Status == "Active"))
				.ToListAsync();
			foreach (var a in actives)
			{
				a.EndDate = a.EndDate ?? today;
				a.Status = "Closed";
				a.Reviser = reviser;
				a.RevisedDate = now;
			}
		}

		await _db.SaveChangesAsync();

		if (emailChanged || deactivated)
			await _refreshTokens.RevokeAllForUserAsync(user.Id, "member updated by admin");

		return Json(new { ok = true });
	}

	// 新增會員：等級 MR001、Member 角色、隨機密碼（只顯示一次，由管理員轉交）
	[HttpPost]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> Create([FromForm] string email,
											[FromForm] string lastName,
											[FromForm] string firstName,
											[FromForm] string? phone)
	{
		if (UserProfileRules.CheckEmail(email) is string e1) return Fail(e1);
		if (UserProfileRules.CheckName(lastName, firstName) is string e2) return Fail(e2);
		if (UserProfileRules.CheckPhone(phone) is string e3) return Fail(e3);

		var trimmedEmail = email.Trim();
		if (await _userMgr.FindByEmailAsync(trimmedEmail) != null) return Fail("Email 已存在");

		if (!await _roleMgr.RoleExistsAsync(AccountGuard.MemberRole))
			return Fail("系統尚未建立 Member 角色");

		var user = new ApplicationUser
		{
			Id = Guid.NewGuid().ToString(),
			UserNumberId = 0, // 由資料庫序列產生
			UserName = trimmedEmail,
			NormalizedUserName = _userMgr.NormalizeName(trimmedEmail),
			Email = trimmedEmail,
			NormalizedEmail = _userMgr.NormalizeEmail(trimmedEmail),
			LastName = lastName.Trim(),
			FirstName = firstName.Trim(),
			PhoneNumber = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim(),
			Gender = "N/A",
			MemberRankId = DEFAULT_MEMBER_RANK,
			IsActive = true,
			CreatedDate = DateTime.UtcNow,
			ActivationDate = DateTime.UtcNow,
			EmailConfirmed = true,
			SecurityStamp = Guid.NewGuid().ToString()
		};

		var tempPassword = GenerateMailPassword.GenerateTempPassword(12);
		var createRes = await _userMgr.CreateAsync(user, tempPassword);
		if (!createRes.Succeeded) return Fail(createRes);

		var addRoleRes = await _userMgr.AddToRoleAsync(user, AccountGuard.MemberRole);
		if (!addRoleRes.Succeeded)
		{
			await _userMgr.DeleteAsync(user); // 沒有角色的帳號不留
			return Fail(addRoleRes);
		}

		return Json(new { ok = true, tempPassword });
	}

	// 就地欄位（姓/名/Email/Phone/啟用）
	[HttpPost]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> UpdateField([FromForm] string userId, [FromForm] string field, [FromForm] string? value)
	{
		var u = await FindMemberAsync(userId);
		if (u == null) return NotFound(new { ok = false, message = "找不到會員" });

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
				var email = value!.Trim();
				u.Email = email; u.UserName = email;
				u.NormalizedEmail = _userMgr.NormalizeEmail(email);
				u.NormalizedUserName = _userMgr.NormalizeName(email);
				invalidateSessions = true;
				break;
			case "phoneNumber":
				if (UserProfileRules.CheckPhone(value) is string e4) return Fail(e4);
				u.PhoneNumber = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
				break;
			case "isActive":
				var active = value == "true" || value == "1" || value?.ToLowerInvariant() == "on";
				invalidateSessions = u.IsActive && !active;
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
			await AccountGuard.InvalidateSessionsAsync(_userMgr, _refreshTokens, u, "member updated by admin");

		return Json(new { ok = true });
	}

	// 重設密碼：產生隨機密碼（只顯示一次），並撤銷該會員所有登入
	[HttpPost]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> ResetPassword([FromForm] string userId)
	{
		var user = await FindMemberAsync(userId);
		if (user == null) return NotFound(new { ok = false, message = "找不到會員" });

		var tempPassword = GenerateMailPassword.GenerateTempPassword(12);
		var token = await _userMgr.GeneratePasswordResetTokenAsync(user);
		var res = await _userMgr.ResetPasswordAsync(user, token, tempPassword); // 會更新 SecurityStamp
		if (!res.Succeeded) return Fail(res);

		await _refreshTokens.RevokeAllForUserAsync(user.Id, "password reset by admin");
		return Json(new { ok = true, tempPassword });
	}

	// ===== helpers =====

	/// <summary>只有 Member 角色的帳號（有任何員工角色的不在這裡管理）</summary>
	private static IQueryable<AspNetUser> MembersOnly(IQueryable<AspNetUser> users)
		=> users.Where(u => u.Roles.Any(r => r.Name == AccountGuard.MemberRole)
						 && u.Roles.All(r => r.Name == AccountGuard.MemberRole));

	private async Task<ApplicationUser?> FindMemberAsync(string? userId)
	{
		if (string.IsNullOrWhiteSpace(userId)) return null;
		var isMember = await MembersOnly(_db.AspNetUsers.AsNoTracking()).AnyAsync(u => u.Id == userId);
		return isMember ? await _userMgr.FindByIdAsync(userId) : null;
	}

	private BadRequestObjectResult Fail(string message) => BadRequest(new { ok = false, message });

	private BadRequestObjectResult Fail(IdentityResult result)
	{
		_logger.LogWarning("會員帳號更新失敗：{Errors}", string.Join("; ", result.Errors.Select(e => e.Code)));
		return BadRequest(new { ok = false, message = string.Join("；", result.Errors.Select(e => e.Description)) });
	}

	private sealed class MemberWithFlag
	{
		public AspNetUser U { get; set; } = default!;
		public bool HasBlack { get; set; }
	}
}
