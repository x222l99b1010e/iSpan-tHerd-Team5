using Microsoft.AspNetCore.Identity;
using System.Security.Claims;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;

namespace tHerdBackend.Services.USER
{
	/// <summary>前台會員登入的檢查。通過之後怎麼發憑證由前台 API 處理</summary>
	public class MemberSignInService
	{
		// 帳號不存在時也算一次密碼，花的時間差不多，才不能從回應快慢試出誰有帳號
		private static readonly string UnknownUserHash = new PasswordHasher<ApplicationUser>().HashPassword(null!, "unknown-user");

		private readonly UserManager<ApplicationUser> _users;
		private readonly LockoutGuard _guard;
		private readonly MemberAccountService _accounts;
		private readonly TwoFactorService _twoFactor;
		private readonly OneTimeTickets _tickets;

		public MemberSignInService(UserManager<ApplicationUser> users, LockoutGuard guard, MemberAccountService accounts,
			TwoFactorService twoFactor, OneTimeTickets tickets)
		{
			_users = users;
			_guard = guard;
			_accounts = accounts;
			_twoFactor = twoFactor;
			_tickets = tickets;
		}

		/// <summary>檢查信箱與密碼。密碼正確之前，不管什麼原因都回同一個訊息</summary>
		public async Task<ApplicationUser> CheckPasswordAsync(string email, string password)
		{
			if (password.Length > UserProfileRules.MaxPasswordLength) throw WrongPassword();
			var user = await _users.FindByEmailAsync(email.Trim());
			if (user?.PasswordHash == null || await _users.IsLockedOutAsync(user))
			{
				_users.PasswordHasher.VerifyHashedPassword(null!, UnknownUserHash, password);
				throw WrongPassword();
			}
			// 有兩步驟驗證的要等驗證碼也通過才歸零，否則知道密碼的人可以一直重來猜驗證碼
			if (await _guard.TryAsync(user, () => _users.CheckPasswordAsync(user, password), resetOnPass: !user.TwoFactorEnabled) != AttemptResult.Passed)
				throw WrongPassword();
			EnsureActive(user);
			return user;
		}

		private UserFacingException WrongPassword()
		{
			var lockout = _users.Options.Lockout;
			return new($"電子郵件或密碼不正確。連續輸錯 {lockout.MaxFailedAccessAttempts} 次會鎖住 {lockout.DefaultLockoutTimeSpan.TotalMinutes:0} 分鐘，忘記的話可以重設密碼");
		}

		private static void EnsureActive(ApplicationUser user)
		{
			if (!user.IsActive) throw new UserFacingException("這個帳號已經停用，請聯絡客服");
		}

		/// <summary>Google 登入：綁過的直接找帳號，沒綁過的用 Google 確認過的信箱綁定或建立會員</summary>
		public async Task<ApplicationUser> CheckExternalAsync(ExternalLoginInfo info)
		{
			var user = await _users.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
			if (user == null)
			{
				var email = info.Principal.FindFirstValue(ClaimTypes.Email);
				var isVerified = string.Equals(info.Principal.FindFirstValue("email_verified"), "true", StringComparison.OrdinalIgnoreCase);
				if (string.IsNullOrWhiteSpace(email) || !isVerified) throw new UserFacingException("Google 沒有確認過這個帳號的電子郵件，請改用電子郵件與密碼登入");

				user = await _users.FindByEmailAsync(email);
				if (user == null)
				{
					user = await _accounts.CreateFromExternalAsync(email, info.Principal.FindFirstValue(ClaimTypes.Surname), info.Principal.FindFirstValue(ClaimTypes.GivenName));
				}
				else
				{
					EnsureActive(user);
					if (RoleNames.IsStaff(await _users.GetRolesAsync(user))) throw new UserFacingException("員工帳號請用電子郵件與密碼登入");
					await TakeOverUnconfirmedAsync(user);
				}
				AccountEditor.Ensure(await _users.AddLoginAsync(user, info));
			}
			EnsureActive(user);
			return user;
		}

		// 信箱沒驗證過的帳號可能是別人先拿這個信箱註冊的：密碼作廢，免得他也登得進來
		private async Task TakeOverUnconfirmedAsync(ApplicationUser user)
		{
			if (user.EmailConfirmed) return;
			user.EmailConfirmed = true;
			AccountEditor.Ensure(await _users.RemovePasswordAsync(user));
		}

		/// <summary>用轉址代碼換回帳號，代碼用一次就失效</summary>
		public async Task<(ApplicationUser user, bool remember)> RedeemExternalAsync(string? code)
		{
			var ticket = await _tickets.TakeAsync(OneTimeTickets.External, code) ?? throw new UserFacingException("登入逾時，請重新登入");
			return (await FindAsync(ticket.UserId), ticket.RememberMe);
		}

		/// <summary>兩步驟登入的第二步</summary>
		public async Task<(ApplicationUser user, bool remember)> CheckTwoFactorAsync(string? ticketCode, string? code)
		{
			var ticket = await _tickets.FindAsync(OneTimeTickets.TwoFactor, ticketCode) ?? throw TwoFactorExpired();
			var user = await FindAsync(ticket.UserId);
			await _twoFactor.RequireCodeAsync(user, code);
			// 輸錯可以再試，所以驗證碼正確才作廢
			_ = await _tickets.TakeAsync(OneTimeTickets.TwoFactor, ticketCode) ?? throw TwoFactorExpired();
			return (user, ticket.RememberMe);
		}

		private static UserFacingException TwoFactorExpired() => new("輸入驗證碼的時間超過 5 分鐘，請重新登入");

		private async Task<ApplicationUser> FindAsync(string userId)
		{
			var user = await _users.FindByIdAsync(userId) ?? throw new UserFacingException("找不到帳號，請重新登入");
			EnsureActive(user);
			return user;
		}
	}
}
