using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Services.USER;
using tHerdBackend.USER.Rcl.Services;

namespace tHerdBackend.USER.Rcl.Areas.USER.Controllers
{
	/// <summary>
	/// 員工自己的個人資料：只動登入中的這個帳號，每個員工都能進
	/// </summary>
	[Area("USER")]
	[Route("USER/[controller]/[action]")]
	public class MeController : Controller
	{
		private readonly UserManager<ApplicationUser> _userMgr;
		private readonly SignInManager<ApplicationUser> _signInMgr;
		private readonly ICurrentUser _me;
		private readonly IRefreshTokenService _refreshTokens;

		public MeController(
			UserManager<ApplicationUser> userMgr,
			SignInManager<ApplicationUser> signInMgr,
			ICurrentUser me,
			IRefreshTokenService refreshTokens)
		{
			_userMgr = userMgr;
			_signInMgr = signInMgr;
			_me = me;
			_refreshTokens = refreshTokens;
		}

		[HttpGet]
		public async Task<IActionResult> Index()
		{
			var user = await _userMgr.FindByIdAsync(_me.Id);
			if (user == null) return NotFound();

			return View(new MeProfileVm
			{
				UserNumberId = user.UserNumberId,
				LastName = user.LastName,
				FirstName = user.FirstName,
				Email = user.Email,
				PhoneNumber = user.PhoneNumber,
				Gender = user.Gender,
				BirthDate = user.BirthDate,
				Address = user.Address,
				TwoFactorEnabled = user.TwoFactorEnabled
			});
		}

		// 更新自己的基本資料。Email 就是登入帳號，改它要再輸入目前密碼，並登出其他裝置
		[HttpPost]
		public async Task<IActionResult> UpdateProfile(
			[FromForm] string lastName,
			[FromForm] string firstName,
			[FromForm] string email,
			[FromForm] string? phoneNumber,
			[FromForm] string? gender,
			[FromForm] DateTime? birthDate,
			[FromForm] string? address,
			[FromForm] string? currentPassword)
		{
			var user = await _userMgr.FindByIdAsync(_me.Id);
			if (user == null) return Fail("使用者不存在");

			var error = UserProfileRules.CheckProfile(lastName, firstName, phoneNumber, address, gender, user.Gender, birthDate, TaiwanTime.Today)
				?? UserProfileRules.CheckEmail(email);
			if (error != null) return Fail(error);

			var newEmail = email.Trim();
			var emailChanged = !string.Equals(user.Email, newEmail, StringComparison.OrdinalIgnoreCase);
			if (emailChanged)
			{
				if (string.IsNullOrEmpty(currentPassword)) return Fail("修改 Email 需要輸入目前密碼");
				if (!(await _signInMgr.CheckPasswordSignInAsync(user, currentPassword, lockoutOnFailure: true)).Succeeded)
					return Fail("目前密碼不正確，或帳號因連續輸錯而暫時鎖定");
			}

			user.LastName = lastName.Trim();
			user.FirstName = firstName.Trim();
			if (!string.IsNullOrWhiteSpace(gender)) user.Gender = gender.Trim();
			user.BirthDate = birthDate;
			user.Address = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
			user.Email = newEmail;
			user.UserName = newEmail;
			user.PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();
			user.RevisedDate = TaiwanTime.Now;
			user.Reviser = user.UserNumberId;

			var res = await _userMgr.UpdateAsync(user);
			if (!res.Succeeded) return Fail(AccountGuard.Describe(res));

			if (emailChanged)
				await AccountGuard.InvalidateSessionsAsync(_userMgr, _refreshTokens, user, "email changed");

			// 換發這次的登入：右上角的姓名跟著更新，也不會被上面的登出影響
			await _signInMgr.RefreshSignInAsync(user);
			return Json(new { ok = true });
		}

		// 自己改密碼（需要舊密碼；新密碼強度由 Identity 的密碼規則檢查）
		[HttpPost]
		public async Task<IActionResult> ChangePassword([FromForm] string oldPassword, [FromForm] string newPassword)
		{
			if (string.IsNullOrWhiteSpace(oldPassword) || string.IsNullOrWhiteSpace(newPassword))
				return Fail("請輸入舊密碼與新密碼");
			if (newPassword.Length > 100) return Fail("新密碼最多 100 字");

			var user = await _userMgr.FindByIdAsync(_me.Id);
			if (user == null) return Fail("使用者不存在");

			var res = await _userMgr.ChangePasswordAsync(user, oldPassword, newPassword);
			if (!res.Succeeded) return Fail(AccountGuard.Describe(res));

			// 前台與後台共用帳號：改密碼後撤銷前台的 refresh token；後台這次的登入換成新的 SecurityStamp
			await _refreshTokens.RevokeAllForUserAsync(user.Id, "password changed");
			await _signInMgr.RefreshSignInAsync(user);
			return Json(new { ok = true });
		}

		private BadRequestObjectResult Fail(string message) => BadRequest(new { ok = false, message });
	}
}
