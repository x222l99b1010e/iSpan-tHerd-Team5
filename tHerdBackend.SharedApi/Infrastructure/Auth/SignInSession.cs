using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text.RegularExpressions;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Services.USER;

namespace tHerdBackend.SharedApi.Infrastructure.Auth
{
	/// <summary>
	/// 前台這個瀏覽器的登入狀態。登入憑證（兩小時）由網頁留在記憶體；續期憑證放在 HttpOnly cookie，
	/// 網頁的程式讀不到，就算被注入腳本也拿不走
	/// </summary>
	public class SignInSession
	{
		private const string RefreshCookie = "tHerd.refresh";
		private const string GuestCookie = "tHerd.guest";
		private const string CookiePath = "/api/auth";

		// cookie 內容的開頭記著有沒有勾「保持登入」，續期時才知道新的 cookie 要不要留到關掉瀏覽器之後
		private const string RememberPrefix = "1.";
		private const string SessionPrefix = "0.";
		private static readonly TimeSpan RememberLifetime = TimeSpan.FromDays(14);
		private static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(1);
		private static readonly TimeSpan GuestLifetime = TimeSpan.FromDays(30);

		private static readonly Regex GuestIdPattern = new("^[a-f0-9]{32}$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

		private readonly IHttpContextAccessor _http;
		private readonly IWebHostEnvironment _env;
		private readonly UserManager<ApplicationUser> _users;
		private readonly IJwtTokenService _jwt;
		private readonly IRefreshTokenService _refreshTokens;
		private readonly OneTimeTickets _tickets;
		private readonly IShoppingCartRepository _carts;
		private readonly ILogger<SignInSession> _logger;

		public SignInSession(IHttpContextAccessor http, IWebHostEnvironment env, UserManager<ApplicationUser> users, IJwtTokenService jwt,
			IRefreshTokenService refreshTokens, OneTimeTickets tickets, IShoppingCartRepository carts, ILogger<SignInSession> logger)
		{
			_http = http;
			_env = env;
			_users = users;
			_jwt = jwt;
			_refreshTokens = refreshTokens;
			_tickets = tickets;
			_carts = carts;
			_logger = logger;
		}

		private HttpContext Context => _http.HttpContext!;

		#region 登入與續期

		/// <summary>密碼或 Google 已經通過：信箱沒驗證或要兩步驟驗證時先停在那一步，否則完成登入</summary>
		public async Task<SignInDto> ContinueAsync(ApplicationUser user, bool remember)
		{
			if (!user.EmailConfirmed) return new SignInDto { NeedsEmailConfirm = true };
			if (user.TwoFactorEnabled)
				return new SignInDto { TwoFactorTicket = await _tickets.CreateAsync(OneTimeTickets.TwoFactor, new(user.Id, remember)) };
			return await StartAsync(user, remember);
		}

		/// <summary>完成登入：發憑證，並把這個瀏覽器的訪客購物車併進會員的</summary>
		public async Task<SignInDto> StartAsync(ApplicationUser user, bool remember)
		{
			var (result, jti) = await CreateAsync(user);
			WriteRefreshCookie(await _refreshTokens.IssueAsync(user.Id, jti, LifetimeOf(remember)), remember);
			await MergeGuestCartAsync(user);
			await _users.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(set => set.SetProperty(u => u.LastLoginDate, TaiwanTime.Now));
			_logger.LogInformation("帳號 {UserNumberId} 登入前台", user.UserNumberId);
			return result;
		}

		/// <summary>用 cookie 的續期憑證換新的登入憑證；沒有登入或已經失效時回 null</summary>
		public async Task<SignInDto?> RefreshAsync()
		{
			if (ReadRefreshCookie() is not { } cookie) return null;
			try
			{
				var current = await _refreshTokens.ValidateAsync(cookie.token);
				var user = await _users.FindByIdAsync(current.UserId);
				if (user is { IsActive: true })
				{
					var (result, jti) = await CreateAsync(user);
					WriteRefreshCookie(await _refreshTokens.RotateAsync(current, jti, LifetimeOf(cookie.remember)), cookie.remember);
					return result;
				}
			}
			catch (SecurityTokenException)
			{
				// 過期、登出過或在別的地方改了密碼，當作沒有登入
			}
			DeleteRefreshCookie();
			return null;
		}

		/// <summary>改密碼、開關兩步驟驗證之後其他裝置都要重新登入，這個瀏覽器換一張新的繼續用</summary>
		public async Task<SignInDto> RestartAsync(ApplicationUser user, string reason)
		{
			var remember = ReadRefreshCookie()?.remember ?? false;
			await _refreshTokens.RevokeAllForUserAsync(user.Id, reason);
			var (result, jti) = await CreateAsync(user);
			WriteRefreshCookie(await _refreshTokens.IssueAsync(user.Id, jti, LifetimeOf(remember)), remember);
			return result;
		}

		public async Task EndAsync()
		{
			if (ReadRefreshCookie() is { } cookie) await _refreshTokens.SignOutAsync(cookie.token);
			DeleteRefreshCookie();
		}

		private async Task<(SignInDto result, string jti)> CreateAsync(ApplicationUser user)
		{
			var roles = await _users.GetRolesAsync(user);
			var (token, expiresAt, jti) = _jwt.Generate(user, roles);
			return (new SignInDto { AccessToken = token, ExpiresAt = expiresAt, User = ToMe(user, roles) }, jti);
		}

		public static MeDto ToMe(ApplicationUser user, IEnumerable<string> roles) => new()
		{
			Id = user.Id,
			UserNumberId = user.UserNumberId,
			Email = user.Email ?? "",
			Name = $"{user.LastName}{user.FirstName}",
			Roles = roles.ToList()
		};

		#endregion

		#region 訪客

		/// <summary>訪客購物車的編號。存在瀏覽器的 cookie，網站重新啟動也找得回來</summary>
		public string EnsureGuestId()
		{
			var id = ReadGuestId() ?? Guid.NewGuid().ToString("N");
			Context.Response.Cookies.Append(GuestCookie, id, CookieOptions(GuestLifetime));
			return id;
		}

		private string? ReadGuestId()
			=> Context.Request.Cookies[GuestCookie] is { } id && GuestIdPattern.IsMatch(id) ? id : null;

		private async Task MergeGuestCartAsync(ApplicationUser user)
		{
			if (ReadGuestId() is not { } guestId) return;
			try
			{
				await _carts.MergeGuestCartAsync(guestId, user.UserNumberId);
			}
			catch (Exception ex)
			{
				// 購物車沒併成功不影響登入，訪客的購物車還在
				_logger.LogError(ex, "訪客購物車合併失敗 UserNumberId={UserNumberId}", user.UserNumberId);
			}
		}

		#endregion

		#region cookie

		private static TimeSpan LifetimeOf(bool remember) => remember ? RememberLifetime : SessionLifetime;

		private (string token, bool remember)? ReadRefreshCookie()
		{
			var value = Context.Request.Cookies[RefreshCookie];
			if (value == null || value.Length <= RememberPrefix.Length) return null;
			return (value[RememberPrefix.Length..], value.StartsWith(RememberPrefix, StringComparison.Ordinal));
		}

		private void WriteRefreshCookie(string token, bool remember)
			=> Context.Response.Cookies.Append(RefreshCookie, (remember ? RememberPrefix : SessionPrefix) + token, CookieOptions(remember ? RememberLifetime : null));

		private void DeleteRefreshCookie() => Context.Response.Cookies.Delete(RefreshCookie, CookieOptions(null));

		// 本機開發的前台是 http，正式環境一律 https
		private CookieOptions CookieOptions(TimeSpan? maxAge) => new()
		{
			HttpOnly = true,
			Secure = !_env.IsDevelopment(),
			SameSite = SameSiteMode.Strict,
			Path = CookiePath,
			MaxAge = maxAge,
			IsEssential = true
		};

		#endregion
	}
}
