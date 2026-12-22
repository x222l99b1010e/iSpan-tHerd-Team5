using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;

namespace tHerdBackend.CS.Rcl.Areas.CS.Controllers
{
	/// <summary>
	/// 即時客服。聊天室在前台 API，只認 JWT：這裡用登入中的員工身分簽一張給聊天頁連線，
	/// 所以後台的 Jwt 設定要和前台 API 相同；聊天室網址是設定檔的 CustomerChat:HubUrl
	/// </summary>
	[Area("CS")]
	public class ChatController : Controller
	{
		private readonly UserManager<ApplicationUser> _users;
		private readonly IJwtTokenService _jwt;
		private readonly IConfiguration _config;
		private readonly ICurrentUser _me;
		private readonly ILogger<ChatController> _logger;

		public ChatController(UserManager<ApplicationUser> users, IJwtTokenService jwt, IConfiguration config, ICurrentUser me, ILogger<ChatController> logger)
		{
			_users = users;
			_jwt = jwt;
			_config = config;
			_me = me;
			_logger = logger;
		}

		[HttpGet]
		public IActionResult Index()
		{
			ViewData["HubUrl"] = _config["CustomerChat:HubUrl"];
			ViewData["StaffId"] = _me.UserNumberId;
			return View();
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> HubToken()
		{
			var user = await _users.GetUserAsync(User);
			if (user is not { IsActive: true }) return Unauthorized();
			try
			{
				var (token, _, _) = _jwt.Generate(user, await _users.GetRolesAsync(user));
				return Json(new { token });
			}
			catch (InvalidOperationException ex)
			{
				_logger.LogWarning(ex, "後台沒有 Jwt 設定，無法連線即時客服");
				return StatusCode(503, new { message = "後台還沒有設定 Jwt（要和前台 API 相同），請聯絡系統管理員" });
			}
		}
	}
}
