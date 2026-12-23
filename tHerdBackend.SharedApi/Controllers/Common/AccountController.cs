using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.USER;
using tHerdBackend.SharedApi.Infrastructure;

namespace tHerdBackend.SharedApi.Controllers.Common
{
	/// <summary>註冊、驗證信箱與重設密碼。信箱有沒有註冊過都回同樣的結果</summary>
	[ApiController]
	[Route("api/auth")]
	public class AccountController : ControllerBase
	{
		private readonly MemberAccountService _accounts;

		public AccountController(MemberAccountService accounts) => _accounts = accounts;

		[HttpPost("register")]
		[EnableRateLimiting(RateLimits.Mail)]
		public async Task<IActionResult> Register([FromBody] RegisterDto dto, CancellationToken ct)
		{
			await _accounts.RegisterAsync(dto, ct);
			return Done();
		}

		[HttpPost("resend-confirm")]
		[EnableRateLimiting(RateLimits.Mail)]
		public async Task<IActionResult> ResendConfirm([FromBody] EmailDto dto)
		{
			await _accounts.ResendConfirmAsync(dto.Email);
			return Done();
		}

		[HttpPost("confirm-email")]
		[EnableRateLimiting(RateLimits.SignIn)]
		public async Task<IActionResult> ConfirmEmail([FromBody] MailLinkDto dto)
		{
			await _accounts.ConfirmEmailAsync(dto);
			return Done();
		}

		[HttpPost("forgot")]
		[EnableRateLimiting(RateLimits.Mail)]
		public async Task<IActionResult> Forgot([FromBody] EmailDto dto)
		{
			await _accounts.ForgotPasswordAsync(dto.Email);
			return Done();
		}

		[HttpPost("reset-password")]
		[EnableRateLimiting(RateLimits.SignIn)]
		public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordDto dto)
		{
			await _accounts.ResetPasswordAsync(dto);
			return Done();
		}

		private OkObjectResult Done() => Ok(ApiResponse<bool>.Ok(true));
	}
}
