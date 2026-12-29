using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.USER;
using tHerdBackend.SharedApi.Infrastructure;
using tHerdBackend.SharedApi.Infrastructure.Auth;

namespace tHerdBackend.SharedApi.Controllers.Common
{
	/// <summary>會員自己的兩步驟驗證設定。啟用或停用後其他裝置都要重新登入，這個瀏覽器的 cookie 會換新</summary>
	[ApiController]
	[Authorize]
	[Route("api/auth/2fa")]
	public class TwoFactorController : ControllerBase
	{
		private readonly TwoFactorService _twoFactor;
		private readonly ICurrentUserService _me;
		private readonly SignInSession _session;

		public TwoFactorController(TwoFactorService twoFactor, ICurrentUserService me, SignInSession session)
		{
			_twoFactor = twoFactor;
			_me = me;
			_session = session;
		}

		[HttpGet]
		public async Task<IActionResult> Status(CancellationToken ct)
			=> Ok(ApiResponse<TwoFactorStatusDto>.Ok(await _twoFactor.GetStatusAsync(await _me.GetRequiredUserAsync(ct))));

		[HttpPost("setup")]
		[EnableRateLimiting(RateLimits.SignIn)]
		public async Task<IActionResult> Setup([FromBody] TwoFactorSetupRequest dto, CancellationToken ct)
			=> Ok(ApiResponse<TwoFactorSetupDto>.Ok(await _twoFactor.StartSetupAsync(await _me.GetRequiredUserAsync(ct), dto.Password)));

		[HttpPost("enable")]
		[EnableRateLimiting(RateLimits.SignIn)]
		public async Task<IActionResult> Enable([FromBody] TwoFactorCodeDto dto, CancellationToken ct)
		{
			var user = await _me.GetRequiredUserAsync(ct);
			var recoveryCodes = await _twoFactor.EnableAsync(user, dto.Code);
			await _session.RestartAsync(user, "two-factor enabled");
			return Ok(ApiResponse<IReadOnlyList<string>>.Ok(recoveryCodes));
		}

		[HttpPost("disable")]
		[EnableRateLimiting(RateLimits.SignIn)]
		public async Task<IActionResult> Disable([FromBody] TwoFactorCodeDto dto, CancellationToken ct)
		{
			var user = await _me.GetRequiredUserAsync(ct);
			await _twoFactor.DisableAsync(user, dto.Code);
			await _session.RestartAsync(user, "two-factor disabled");
			return Ok(ApiResponse<bool>.Ok(true));
		}
	}
}
