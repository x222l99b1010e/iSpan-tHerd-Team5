using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.USER.Rcl.Areas.USER.Controllers
{
	/// <summary>
	/// 員工自己的個人資料：每個員工都能進
	/// </summary>
	[Area("USER")]
	[Route("USER/[controller]/[action]")]
	public class MeController : Controller
	{
		private readonly IMyAccountService _account;

		public MeController(IMyAccountService account) => _account = account;

		[HttpGet]
		public async Task<IActionResult> Index(CancellationToken ct)
			=> await _account.GetProfileAsync(ct) is { } profile ? View(profile) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> UpdateProfile(MyProfileDto form)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			var version = await _account.UpdateProfileAsync(form);
			return Json(new { success = true, message = "個人資料已儲存", version });
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ChangePassword(MyPasswordDto form)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			await _account.ChangePasswordAsync(form);
			return this.Saved("密碼已更新");
		}
	}
}
