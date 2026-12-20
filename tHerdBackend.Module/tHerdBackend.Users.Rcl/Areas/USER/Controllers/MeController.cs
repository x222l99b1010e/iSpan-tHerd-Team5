using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Services.USER;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Infra.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace tHerdBackend.USER.Rcl.Areas.USER.Controllers
{
	[Area("USER")]
	[Authorize]
	[Route("USER/[controller]/[action]")]   // 固定路由 /USER/Me/{action}
	public class MeController : Controller
	{
		private readonly tHerdDBContext _db;
		private readonly UserManager<ApplicationUser> _userMgr;
		private readonly SignInManager<ApplicationUser> _signInMgr;
		private readonly ICurrentUser _me;
		private readonly IRefreshTokenService _refreshTokens;

		public MeController(
			tHerdDBContext db,
			UserManager<ApplicationUser> userMgr,
			SignInManager<ApplicationUser> signInMgr,
			ICurrentUser me,
			IRefreshTokenService refreshTokens)
		{
			_db = db;
			_userMgr = userMgr;
			_signInMgr = signInMgr;
			_me = me;
			_refreshTokens = refreshTokens;
		}

		// 讀取目前登入者資料（給前端 Modal 帶值）
		[HttpGet]
		public async Task<IActionResult> Details()
		{
			var u = await _userMgr.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == _me.Id);
			if (u == null) return NotFound();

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
				isActive = u.IsActive
			});
		}

		// 更新自己的基本資料
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> UpdateProfile(
			[FromForm] string lastName,
			[FromForm] string firstName,
			[FromForm] string email,
			[FromForm] string? phoneNumber,
			[FromForm] string? gender,
			[FromForm] DateTime? birthDate,
			[FromForm] string? address
		)
		{
			var user = await _userMgr.FindByIdAsync(_me.Id);
			if (user == null) return BadRequest(new { ok = false, message = "使用者不存在" });
			if (UserProfileRules.CheckProfile(lastName, firstName, phoneNumber, address, gender, user.Gender, birthDate, TaiwanTime.Today) is string err)
				return BadRequest(new { ok = false, message = err });
			if (UserProfileRules.CheckEmail(email) is string emailErr)
				return BadRequest(new { ok = false, message = emailErr });

			user.LastName = lastName.Trim();
			user.FirstName = firstName.Trim();
			user.Gender = string.IsNullOrWhiteSpace(gender) ? (user.Gender ?? "N/A") : gender.Trim();
			user.BirthDate = birthDate;
			user.Address = string.IsNullOrWhiteSpace(address) ? null : address.Trim();

			var newEmail = email.Trim();
			user.Email = newEmail;
			user.UserName = newEmail;
			user.NormalizedEmail = _userMgr.NormalizeEmail(newEmail);
			user.NormalizedUserName = _userMgr.NormalizeName(newEmail);
			user.PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();
			user.RevisedDate = DateTime.UtcNow;

			var res = await _userMgr.UpdateAsync(user);
			if (!res.Succeeded)
				return BadRequest(new { ok = false, message = string.Join("; ", res.Errors.Select(e => e.Description)) });

			// 更新 Cookie 內的自訂 Claims（FullName / UserNumberId）
			await _signInMgr.RefreshSignInAsync(user);

			return Json(new { ok = true });
		}

		// 自己改密碼（需要舊密碼；新密碼強度檢查）
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ChangePassword(
			[FromForm] string oldPassword,
			[FromForm] string newPassword)
		{
			if (string.IsNullOrWhiteSpace(oldPassword) || string.IsNullOrWhiteSpace(newPassword))
				return BadRequest(new { ok = false, message = "請輸入舊密碼與新密碼" });
			if (newPassword.Length > 100)
				return BadRequest(new { ok = false, message = "新密碼最多 100 字" });

			var strong = System.Text.RegularExpressions.Regex.IsMatch(newPassword, @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{8,}$");
			if (!strong)
				return BadRequest(new { ok = false, message = "新密碼需至少 8 碼且含英文大小寫與數字" });

			var user = await _userMgr.FindByIdAsync(_me.Id);
			if (user == null) return BadRequest(new { ok = false, message = "使用者不存在" });

			var res = await _userMgr.ChangePasswordAsync(user, oldPassword, newPassword);
			if (!res.Succeeded)
				return BadRequest(new { ok = false, message = string.Join("; ", res.Errors.Select(e => e.Description)) });

			// 前台與後台共用帳號：改密碼後撤銷前台的 refresh token；後台這次的登入換成新的 SecurityStamp
			await _refreshTokens.RevokeAllForUserAsync(user.Id, "password changed");
			await _signInMgr.RefreshSignInAsync(user);
			return Json(new { ok = true });
		}

		[HttpGet]
		public async Task<IActionResult> Index()
		{
			var u = await _userMgr.Users.AsNoTracking()
						.FirstOrDefaultAsync(x => x.Id == _me.Id);
			if (u == null) return NotFound();

			var vm = new MeProfileVm
			{
				Id = u.Id,
				UserNumberId = u.UserNumberId,
				LastName = u.LastName,
				FirstName = u.FirstName,
				Email = u.Email,
				PhoneNumber = u.PhoneNumber,
				Gender = u.Gender ?? "N/A",
				BirthDate = u.BirthDate,
				Address = u.Address,
				IsActive = u.IsActive,
				TwoFactorEnabled = await _userMgr.GetTwoFactorEnabledAsync(u),
				HasAuthenticator = !string.IsNullOrEmpty(await _userMgr.GetAuthenticatorKeyAsync(u))
			};
			return View(vm); // 會找 Areas/USER/Views/Me/Index.cshtml
		}
	}
}


