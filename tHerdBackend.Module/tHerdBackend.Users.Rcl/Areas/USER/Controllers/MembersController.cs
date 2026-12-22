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
	/// 會員管理：只能操作「只有 Member 角色」的帳號。有 USER 模組的員工都能用（模組權限由全站篩選器檢查）
	/// </summary>
	[Area("USER")]
	public class MembersController : Controller
	{
		private const string BlockActive = "Active";
		private const string BlockClosed = "Closed";
		private const int MaxBlockReasonLength = 100; // USER_BlockHistory.Reason nvarchar(100)
		private const int MaxBlockScopeLength = 50;   // USER_BlockHistory.Scope nvarchar(50)

		private readonly tHerdDBContext _db;
		private readonly UserManager<ApplicationUser> _userMgr;
		private readonly IRefreshTokenService _refreshTokens;
		private readonly ICurrentUser _me;
		private readonly ILogger<MembersController> _logger;

		public MembersController(
			tHerdDBContext db,
			UserManager<ApplicationUser> userMgr,
			IRefreshTokenService refreshTokens,
			ICurrentUser me,
			ILogger<MembersController> logger)
		{
			_db = db;
			_userMgr = userMgr;
			_refreshTokens = refreshTokens;
			_me = me;
			_logger = logger;
		}

		[HttpGet]
		public IActionResult Index() => View();

		// 會員清單（只有 Member 角色）
		[HttpGet]
		public async Task<IActionResult> Users([FromQuery] DataTableRequest? dt)
		{
			var list = ListQuery.From(dt);
			var members = MembersOnly(_db.AspNetUsers.AsNoTracking());
			var recordsTotal = await members.CountAsync();

			if (list.Keyword != null)
			{
				var (kw, name, number) = (list.Keyword, list.NameKeyword!, list.NumberKeyword);
				members = members.Where(u =>
					(u.LastName + u.FirstName).Contains(name) ||
					(u.Email ?? "").Contains(kw) ||
					(u.PhoneNumber ?? "").Contains(kw) ||
					u.UserNumberId == number);
			}

			var recordsFiltered = await members.CountAsync();

			// 黑名單只算今天生效中的紀錄；已結束或還沒開始的不算
			var today = Today();
			var rows = members.Select(u => new
			{
				u.Id,
				u.UserNumberId,
				u.LastName,
				u.FirstName,
				u.Email,
				u.PhoneNumber,
				u.IsActive,
				u.CreatedDate,
				IsBlocked = _db.UserBlockHistories.Any(b => b.UserNumberId == u.UserNumberId
					&& b.Status == BlockActive && b.StartDate <= today && (b.EndDate == null || b.EndDate >= today))
			});

			var ordered = list.SortBy switch
			{
				"number" => rows.Sort(x => x.UserNumberId, list.Descending),
				"lastName" => rows.Sort(x => x.LastName, list.Descending).ThenBy(x => x.FirstName),
				"firstName" => rows.Sort(x => x.FirstName, list.Descending),
				"email" => rows.Sort(x => x.Email, list.Descending),
				"phoneNumber" => rows.Sort(x => x.PhoneNumber, list.Descending),
				"isActive" => rows.Sort(x => x.IsActive, list.Descending),
				"isBlocked" => rows.Sort(x => x.IsBlocked, list.Descending),
				"createdDate" => rows.Sort(x => x.CreatedDate, list.Descending),
				_ => rows.OrderByDescending(x => x.CreatedDate)
			};

			var page = await ordered.ThenBy(x => x.UserNumberId).Skip(list.Start).Take(list.Length).ToListAsync();

			var data = page.Select(u => new
			{
				id = u.Id,
				number = u.UserNumberId,
				lastName = u.LastName,
				firstName = u.FirstName,
				email = u.Email,
				phoneNumber = u.PhoneNumber,
				isActive = u.IsActive,
				isBlocked = u.IsBlocked,
				createdDate = u.CreatedDate.ToString("yyyy-MM-dd HH:mm")
			});

			return Json(new { draw = list.Draw, recordsTotal, recordsFiltered, data });
		}

		// 取得詳細（含等級與還沒結束的黑名單）
		[HttpGet]
		public async Task<IActionResult> Details(string id)
		{
			var u = await MembersOnly(_db.AspNetUsers.AsNoTracking()).FirstOrDefaultAsync(x => x.Id == id);
			if (u == null) return NotFound();

			var rankName = await _db.UserMemberRanks.AsNoTracking()
				.Where(r => r.MemberRankId == u.MemberRankId)
				.Select(r => r.RankName)
				.FirstOrDefaultAsync();

			// 還沒開始的紀錄也帶出來，勾選狀態才不會在存檔時把預定的紀錄結束掉
			var block = await CurrentBlockAsync(u.UserNumberId, tracking: false);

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
				rank = rankName ?? u.MemberRankId,
				version = u.ConcurrencyStamp,
				block = block == null ? null : new
				{
					reason = block.Reason,
					scope = block.Scope,
					startDate = block.StartDate.ToString("yyyy-MM-dd"),
					endDate = block.EndDate?.ToString("yyyy-MM-dd")
				}
			});
		}

		// 儲存詳細（基本資料 + 黑名單）：全部檢查完才寫入，會員資料與黑名單同一次存檔
		[HttpPost]
		public async Task<IActionResult> UpdateDetails(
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
			[FromForm] bool isBlacklisted,
			[FromForm] string? blockReason,
			[FromForm] string? blockScope,
			[FromForm] DateOnly? blockStartDate,
			[FromForm] DateOnly? blockEndDate)
		{
			var user = await MembersOnly(_db.AspNetUsers).FirstOrDefaultAsync(x => x.Id == id);
			if (user == null) return MemberNotFound();
			if (user.ConcurrencyStamp != version)
				return Fail("這位會員的資料剛被別人改過，請關閉視窗重新開啟再修改");

			var today = Today();
			var error = UserProfileRules.CheckProfile(lastName, firstName, phoneNumber, address, gender, user.Gender, birthDate, TaiwanTime.Today)
				?? UserProfileRules.CheckEmail(email)
				?? (isBlacklisted ? CheckBlock(blockReason, blockScope, blockStartDate ?? today, blockEndDate) : null)
				?? await CheckAccountNameAsync(user.Id, email.Trim());
			if (error != null) return Fail(error);

			var newEmail = email.Trim();
			var emailChanged = !string.Equals(user.Email, newEmail, StringComparison.OrdinalIgnoreCase);
			var deactivated = user.IsActive && !isActive;
			var now = TaiwanTime.Now;

			user.LastName = lastName.Trim();
			user.FirstName = firstName.Trim();
			if (!string.IsNullOrWhiteSpace(gender)) user.Gender = gender.Trim();
			user.BirthDate = birthDate;
			user.Address = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
			user.IsActive = isActive;
			if (isActive) user.ActivationDate ??= now;
			user.Email = newEmail;
			user.UserName = newEmail;
			user.NormalizedEmail = _userMgr.NormalizeEmail(newEmail);
			user.NormalizedUserName = _userMgr.NormalizeName(newEmail);
			user.PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();
			user.RevisedDate = now;
			user.Reviser = _me.UserNumberId;
			user.ConcurrencyStamp = Guid.NewGuid().ToString();
			if (emailChanged || deactivated)
				user.SecurityStamp = Guid.NewGuid().ToString(); // 讓既有登入失效

			if (isBlacklisted)
				await SaveBlockAsync(user.UserNumberId, blockReason!, blockScope, blockStartDate ?? today, blockEndDate, now);
			else
				await CloseBlocksAsync(user.UserNumberId, today, now);

			await _db.SaveChangesAsync();

			if (emailChanged || deactivated)
				await _refreshTokens.RevokeAllForUserAsync(user.Id, "member updated by admin");

			Audit(deactivated ? "停用" : "修改詳細資料", user.UserNumberId);
			return Json(new { ok = true });
		}

		// 新增會員：一般會員等級、Member 角色、隨機密碼（只顯示一次，由管理員轉交）
		[HttpPost]
		public async Task<IActionResult> Create([FromForm] string email,
												[FromForm] string lastName,
												[FromForm] string firstName,
												[FromForm] string? phone)
		{
			var error = UserProfileRules.CheckEmail(email)
				?? UserProfileRules.CheckName(lastName, firstName)
				?? UserProfileRules.CheckPhone(phone);
			if (error != null) return Fail(error);

			var now = TaiwanTime.Now;
			var user = new ApplicationUser
			{
				UserNumberId = 0, // 由資料庫序列產生
				UserName = email.Trim(),
				Email = email.Trim(),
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

			var tempPassword = GenerateMailPassword.GenerateTempPassword(12);
			var createRes = await _userMgr.CreateAsync(user, tempPassword);
			if (!createRes.Succeeded) return Fail(createRes);

			var addRoleRes = await _userMgr.AddToRoleAsync(user, RoleNames.Member);
			if (!addRoleRes.Succeeded)
			{
				await _userMgr.DeleteAsync(user); // 沒有角色的帳號不留
				return Fail(addRoleRes);
			}

			Audit("新增會員", user.UserNumberId);
			return Json(new { ok = true, tempPassword });
		}

		// 就地欄位（姓/名/Email/電話/啟用）
		[HttpPost]
		public async Task<IActionResult> UpdateField([FromForm] string userId, [FromForm] string field, [FromForm] string? value)
		{
			var user = await FindMemberAsync(userId);
			if (user == null) return MemberNotFound();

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
					var email = value!.Trim();
					invalidateSessions = !string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase);
					user.Email = email;
					user.UserName = email;
					break;
				case "phoneNumber":
					if (UserProfileRules.CheckPhone(value) is string phoneError) return Fail(phoneError);
					user.PhoneNumber = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
					break;
				case "isActive":
					var active = value == "true";
					invalidateSessions = user.IsActive && !active;
					user.IsActive = active;
					if (active) user.ActivationDate ??= TaiwanTime.Now;
					break;
				default:
					return Fail("不允許的欄位");
			}

			user.Reviser = _me.UserNumberId;
			user.RevisedDate = TaiwanTime.Now;
			var res = await _userMgr.UpdateAsync(user);
			if (!res.Succeeded) return Fail(res);

			if (invalidateSessions)
				await AccountGuard.InvalidateSessionsAsync(_userMgr, _refreshTokens, user, "member updated by admin");

			Audit($"修改 {field}", user.UserNumberId);
			return Json(new { ok = true });
		}

		// 重設密碼：產生隨機密碼（只顯示一次），並撤銷該會員所有登入
		[HttpPost]
		public async Task<IActionResult> ResetPassword([FromForm] string userId)
		{
			var user = await FindMemberAsync(userId);
			if (user == null) return MemberNotFound();

			var tempPassword = GenerateMailPassword.GenerateTempPassword(12);
			var token = await _userMgr.GeneratePasswordResetTokenAsync(user);
			var res = await _userMgr.ResetPasswordAsync(user, token, tempPassword); // 會更新 SecurityStamp
			if (!res.Succeeded) return Fail(res);

			await _refreshTokens.RevokeAllForUserAsync(user.Id, "password reset by admin");
			Audit("重設密碼", user.UserNumberId);
			return Json(new { ok = true, tempPassword });
		}

		// 黑名單的開始、結束日是台灣日期
		private static DateOnly Today() => DateOnly.FromDateTime(TaiwanTime.Today);

		private static string? CheckBlock(string? reason, string? scope, DateOnly start, DateOnly? end)
		{
			if (string.IsNullOrWhiteSpace(reason)) return "請輸入黑名單原因";
			if (reason.Trim().Length > MaxBlockReasonLength) return $"黑名單原因最多 {MaxBlockReasonLength} 字";
			if (scope?.Trim().Length > MaxBlockScopeLength) return $"黑名單範圍最多 {MaxBlockScopeLength} 字";
			if (end < start) return "黑名單結束日不可早於開始日";
			return null;
		}

		/// <summary>Email 就是登入帳號：能不能用、有沒有重複，和新增帳號套用同一套 Identity 規則</summary>
		private async Task<string?> CheckAccountNameAsync(string userId, string email)
		{
			var candidate = new ApplicationUser { Id = userId, UserName = email, Email = email };
			foreach (var validator in _userMgr.UserValidators)
			{
				var result = await validator.ValidateAsync(_userMgr, candidate);
				if (!result.Succeeded) return AccountGuard.Describe(result);
			}
			return null;
		}

		/// <summary>還沒結束的黑名單紀錄（包含還沒開始的），一次只會編輯最新那一筆</summary>
		private Task<UserBlockHistory?> CurrentBlockAsync(int userNumberId, bool tracking)
		{
			var today = Today();
			var blocks = tracking ? _db.UserBlockHistories : _db.UserBlockHistories.AsNoTracking();
			return blocks
				.Where(b => b.UserNumberId == userNumberId && b.Status == BlockActive && (b.EndDate == null || b.EndDate >= today))
				.OrderByDescending(b => b.StartDate).ThenByDescending(b => b.BlockHistoryId)
				.FirstOrDefaultAsync();
		}

		private async Task SaveBlockAsync(int userNumberId, string reason, string? scope, DateOnly start, DateOnly? end, DateTime now)
		{
			var block = await CurrentBlockAsync(userNumberId, tracking: true);
			if (block == null)
			{
				block = new UserBlockHistory { UserNumberId = userNumberId, Status = BlockActive, Creator = _me.UserNumberId };
				_db.UserBlockHistories.Add(block);
			}
			else
			{
				block.Reviser = _me.UserNumberId;
			}
			block.Reason = reason.Trim();
			block.Scope = string.IsNullOrWhiteSpace(scope) ? null : scope.Trim();
			block.StartDate = start;
			block.EndDate = end;
			block.RevisedDate = now;
		}

		/// <summary>取消黑名單：到今天為止；還沒開始的結束日不能早於開始日，就停在開始日那天</summary>
		private async Task CloseBlocksAsync(int userNumberId, DateOnly today, DateTime now)
		{
			var active = await _db.UserBlockHistories
				.Where(b => b.UserNumberId == userNumberId && b.Status == BlockActive)
				.ToListAsync();
			foreach (var block in active)
			{
				var lastDay = block.StartDate > today ? block.StartDate : today;
				if (block.EndDate == null || block.EndDate > lastDay) block.EndDate = lastDay;
				block.Status = BlockClosed;
				block.Reviser = _me.UserNumberId;
				block.RevisedDate = now;
			}
		}

		/// <summary>只有 Member 角色的帳號（有任何員工角色的不在這裡管理）</summary>
		private static IQueryable<AspNetUser> MembersOnly(IQueryable<AspNetUser> users)
			=> users.Where(u => u.Roles.Any(r => r.Name == RoleNames.Member)
							 && u.Roles.All(r => r.Name == RoleNames.Member));

		private async Task<ApplicationUser?> FindMemberAsync(string? userId)
		{
			if (string.IsNullOrWhiteSpace(userId)) return null;
			var isMember = await MembersOnly(_db.AspNetUsers.AsNoTracking()).AnyAsync(u => u.Id == userId);
			return isMember ? await _userMgr.FindByIdAsync(userId) : null;
		}

		private void Audit(string action, int target)
			=> _logger.LogInformation("會員管理：{Operator} 對 {Target} {Action}", _me.UserNumberId, target, action);

		private NotFoundObjectResult MemberNotFound() => NotFound(new { ok = false, message = "找不到會員" });

		private BadRequestObjectResult Fail(string message) => BadRequest(new { ok = false, message });

		private BadRequestObjectResult Fail(IdentityResult result)
		{
			_logger.LogWarning("會員帳號更新失敗：{Errors}", string.Join("; ", result.Errors.Select(e => e.Code)));
			return BadRequest(new { ok = false, message = AccountGuard.Describe(result) });
		}
	}
}
