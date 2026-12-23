using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.Common;
using tHerdBackend.Services.USER;
using tHerdBackend.SharedApi.Infrastructure;

namespace tHerdBackend.SharedApi.Controllers.Common
{
	/// <summary>會員自己的兩步驟驗證設定</summary>
	[ApiController]
	[Authorize]
	[Route("api/auth/2fa")]
	public class TwoFactorController : ControllerBase
	{
		private readonly TwoFactorService _twoFactor;
		private readonly ICurrentUserService _me;

		public TwoFactorController(TwoFactorService twoFactor, ICurrentUserService me)
		{
			_twoFactor = twoFactor;
			_me = me;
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
			=> Ok(ApiResponse<IReadOnlyList<string>>.Ok(await _twoFactor.EnableAsync(await _me.GetRequiredUserAsync(ct), dto.Code)));

		[HttpPost("disable")]
		[EnableRateLimiting(RateLimits.SignIn)]
		public async Task<IActionResult> Disable([FromBody] TwoFactorCodeDto dto, CancellationToken ct)
		{
			await _twoFactor.DisableAsync(await _me.GetRequiredUserAsync(ct), dto.Code);
			return Ok(ApiResponse<bool>.Ok(true));
		}
	}
}
