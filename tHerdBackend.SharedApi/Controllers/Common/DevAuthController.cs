using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.SharedApi.Infrastructure.Auth;

namespace tHerdBackend.SharedApi.Controllers.Common
{
	/// <summary>本機開發用固定的測試帳號直接登入；正式環境一律 404</summary>
	[ApiController]
	[Route("api/auth")]
	public class DevAuthController : ControllerBase
	{
		private readonly IWebHostEnvironment _env;
		private readonly IConfiguration _config;
		private readonly UserManager<ApplicationUser> _users;
		private readonly SignInSession _session;

		public DevAuthController(IWebHostEnvironment env, IConfiguration config, UserManager<ApplicationUser> users, SignInSession session)
		{
			_env = env;
			_config = config;
			_users = users;
			_session = session;
		}

		[HttpPost("dev-token")]
		public async Task<IActionResult> DevToken()
		{
			if (!_env.IsDevelopment() || !_config.GetValue<bool>("DevAuth:Enabled")) return NotFound();

			var user = _config["DevAuth:Email"] is { Length: > 0 } email ? await _users.FindByEmailAsync(email) : null;
			if (user is not { IsActive: true }) return BadRequest(ApiResponse<object>.Fail("DevAuth:Email 沒有設定，或測試帳號不存在、已停用"));
			return Ok(ApiResponse<SignInDto>.Ok(await _session.StartAsync(user, remember: false)));
		}
	}
}
