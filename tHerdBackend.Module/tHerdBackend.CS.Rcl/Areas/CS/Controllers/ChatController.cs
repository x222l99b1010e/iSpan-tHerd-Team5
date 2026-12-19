using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;

namespace tHerdBackend.Admin.Areas.CS.Controllers
{
	/// <summary>
	/// 後台即時客服頁。聊天室 Hub 在前台 API，只認 JWT；
	/// 這裡用登入中的員工身分簽一張 token 給聊天頁連線（需要後台也設定和前台 API 相同的 Jwt 設定）。
	/// </summary>
	[Area("CS")]
	public class ChatController : Controller
	{
		private readonly UserManager<ApplicationUser> _userManager;
		private readonly IJwtTokenService _jwt;
		private readonly ILogger<ChatController> _logger;

		public ChatController(UserManager<ApplicationUser> userManager, IJwtTokenService jwt, ILogger<ChatController> logger)
		{
			_userManager = userManager;
			_jwt = jwt;
			_logger = logger;
		}

		public IActionResult Index()
		{
			return View();
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> HubToken()
		{
			var user = await _userManager.GetUserAsync(User);
			if (user == null || !user.IsActive)
				return Unauthorized(new { message = "請重新登入" });

			try
			{
				var roles = await _userManager.GetRolesAsync(user);
				var (token, _, _) = _jwt.Generate(user, roles);
				return Json(new { token });
			}
			catch (InvalidOperationException ex)
			{
				_logger.LogWarning(ex, "後台未設定 Jwt，無法連線即時客服");
				return StatusCode(503, new { message = "後台尚未設定 Jwt（需與前台 API 相同），無法以客服身分連線。" });
			}
		}
	}
}
