using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.Common;
using tHerdBackend.Services.USER;
using tHerdBackend.SharedApi.Infrastructure;
using tHerdBackend.SharedApi.Infrastructure.Auth;

namespace tHerdBackend.SharedApi.Controllers.Common
{
	/// <summary>前台的登入、續期與登出</summary>
	[ApiController]
	[Route("api/auth")]
	public class AuthController : ControllerBase
	{
		private readonly MemberSignInService _signIn;
		private readonly SignInSession _session;
		private readonly ILogger<AuthController> _logger;

		public AuthController(MemberSignInService signIn, SignInSession session, ILogger<AuthController> logger)
		{
			_signIn = signIn;
			_session = session;
			_logger = logger;
		}

		[HttpPost("login")]
		[EnableRateLimiting(RateLimits.SignIn)]
		public async Task<IActionResult> Login([FromBody] LoginDto dto, [FromServices] RecaptchaVerifier recaptcha, CancellationToken ct)
		{
			if (string.IsNullOrWhiteSpace(dto.Email) || string.IsNullOrEmpty(dto.Password)) throw new UserFacingException("請輸入電子郵件與密碼");
			try
			{
				if (!await recaptcha.IsHumanAsync(dto.RecaptchaToken, ct)) throw new UserFacingException("請重新勾選「我不是機器人」");
			}
			catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
			{
				_logger.LogWarning(ex, "人機驗證服務呼叫失敗");
				throw new UserFacingException("人機驗證服務暫時無法使用，請稍後再試");
			}
			var user = await _signIn.CheckPasswordAsync(dto.Email, dto.Password);
			return Result(await _session.ContinueAsync(user, dto.RememberMe));
		}

		/// <summary>兩步驟登入的第二步：驗證器的 6 位數字，或一組復原碼</summary>
		[HttpPost("login-2fa")]
		[EnableRateLimiting(RateLimits.SignIn)]
		public async Task<IActionResult> LoginTwoFactor([FromBody] TwoFactorLoginDto dto)
		{
			var (user, remember) = await _signIn.CheckTwoFactorAsync(dto.Ticket, dto.Code);
			return Result(await _session.StartAsync(user, remember));
		}

		#region Google 登入

		/// <param name="state">前台自己產生的亂數，原樣帶回去給前台核對，免得別人拿自己的登入連結給會員按</param>
		[HttpGet("ExternalLogin")]
		public IActionResult ExternalLogin([FromServices] SignInManager<ApplicationUser> signInManager,
			[FromQuery] string? state, [FromQuery] bool rememberMe = false, [FromQuery] string? redirect = "/")
		{
			var callback = Url.Action(nameof(ExternalLoginCallback), new { rememberMe, redirect = FrontSite.SafePath(redirect), state });
			return Challenge(signInManager.ConfigureExternalAuthenticationProperties(GoogleDefaults.AuthenticationScheme, callback), GoogleDefaults.AuthenticationScheme);
		}

		/// <summary>從 Google 回來。登入憑證不放在網址上，只給一次性代碼，由前台來換</summary>
		[HttpGet("ExternalLoginCallback")]
		public async Task<IActionResult> ExternalLoginCallback([FromServices] SignInManager<ApplicationUser> signInManager,
			[FromServices] OneTimeTickets tickets, [FromServices] FrontSite site,
			[FromQuery] string? state, [FromQuery] bool rememberMe = false, [FromQuery] string? redirect = "/")
		{
			var query = new Dictionary<string, string?> { ["redirect"] = FrontSite.SafePath(redirect), ["state"] = state };
			try
			{
				var info = await signInManager.GetExternalLoginInfoAsync() ?? throw new UserFacingException("Google 登入沒有完成，請再試一次");
				await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
				var user = await _signIn.CheckExternalAsync(info);
				query["code"] = await tickets.CreateAsync(OneTimeTickets.External, new(user.Id, rememberMe));
			}
			catch (UserFacingException ex)
			{
				query["error"] = ex.Message;
			}
			return Redirect(site.Url("/user/login/callback") + QueryString.Create(query));
		}

		[HttpPost("external/exchange")]
		[EnableRateLimiting(RateLimits.SignIn)]
		public async Task<IActionResult> ExchangeExternal([FromBody] TicketDto dto)
		{
			var (user, remember) = await _signIn.RedeemExternalAsync(dto.Code);
			return Result(await _session.ContinueAsync(user, remember));
		}

		#endregion

		[HttpPost("refresh")]
		public async Task<IActionResult> Refresh()
			=> await _session.RefreshAsync() is { } result ? Result(result) : Unauthorized(ApiResponse<object>.Fail("登入已過期，請重新登入"));

		[HttpPost("logout")]
		public async Task<IActionResult> Logout()
		{
			await _session.EndAsync();
			return Ok(ApiResponse<bool>.Ok(true));
		}

		[Authorize]
		[HttpGet("me")]
		public async Task<IActionResult> Me([FromServices] UserManager<ApplicationUser> users)
		{
			var user = await users.GetUserAsync(User);
			return user == null ? Unauthorized(ApiResponse<object>.Fail("這個帳號已經不存在，請重新登入")) : Ok(ApiResponse<MeDto>.Ok(SignInSession.ToMe(user, await users.GetRolesAsync(user))));
		}

		[HttpGet("guest")]
		public IActionResult Guest() => Ok(ApiResponse<string>.Ok(_session.EnsureGuestId()));

		private OkObjectResult Result(SignInDto result) => Ok(ApiResponse<SignInDto>.Ok(result));
	}
}
