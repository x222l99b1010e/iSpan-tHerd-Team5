using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using System.Text;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.Common;

namespace tHerdBackend.Services.USER
{
	/// <summary>
	/// 會員註冊、驗證信箱與重設密碼。不管信箱有沒有註冊過，回應都一樣，只有收得到信的人知道結果
	/// </summary>
	public class MemberAccountService
	{
		private const string DefaultRank = "MR001";
		private const string TryAgain = "系統忙碌中，請再試一次";

		private readonly ApplicationDbContext _app;
		private readonly UserManager<ApplicationUser> _users;
		private readonly IRefreshTokenService _refreshTokens;
		private readonly AccountMailer _mailer;
		private readonly FrontSite _site;

		public MemberAccountService(ApplicationDbContext app, UserManager<ApplicationUser> users, IRefreshTokenService refreshTokens, AccountMailer mailer, FrontSite site)
		{
			_app = app;
			_users = users;
			_refreshTokens = refreshTokens;
			_mailer = mailer;
			_site = site;
		}

		#region 註冊

		public async Task RegisterAsync(RegisterDto dto, CancellationToken ct = default)
		{
			var error = UserProfileRules.CheckEmail(dto.Email)
				?? (string.IsNullOrWhiteSpace(dto.PhoneNumber) ? "請填寫手機號碼" : null)
				?? (string.IsNullOrWhiteSpace(dto.Gender) ? "請選擇性別" : null)
				?? UserProfileRules.CheckProfile(dto.LastName, dto.FirstName, dto.PhoneNumber, null, dto.Gender, null, null, TaiwanTime.Today);
			if (error != null) throw new UserFacingException(error);
			await CheckPasswordRulesAsync(dto.Password);

			var referralCode = dto.UsedReferralCode?.Trim();
			if (string.IsNullOrEmpty(referralCode)) referralCode = null;
			else if (!await _users.Users.AnyAsync(u => u.ReferralCode == referralCode && u.IsActive, ct))
				throw new UserFacingException("找不到這個推薦碼，沒有推薦碼請留空");

			var existing = await _users.FindByEmailAsync(dto.Email!.Trim());
			if (existing != null)
			{
				// 新帳號要算一次密碼雜湊，這裡也算一次，才不能從回應快慢試出信箱有沒有註冊過
				_users.PasswordHasher.HashPassword(existing, dto.Password!);
				if (existing.IsActive) await SendAlreadyRegisteredAsync(existing);
				else SendDisabled(existing);
				return;
			}

			var user = await NewMemberAsync(dto.Email, dto.LastName, dto.FirstName, ct);
			user.PhoneNumber = dto.PhoneNumber!.Trim();
			user.Gender = dto.Gender!.Trim();
			user.UsedReferralCode = referralCode;
			if (await SaveNewAsync(user, () => _users.CreateAsync(user, dto.Password!), ct)) await SendConfirmAsync(user);
		}

		/// <summary>第一次用 Google 登入時建立的會員，信箱由 Google 確認過</summary>
		public async Task<ApplicationUser> CreateFromExternalAsync(string email, string? lastName, string? firstName, CancellationToken ct = default)
		{
			var user = await NewMemberAsync(email, lastName, firstName, ct);
			user.Gender = UserProfileRules.DefaultGender;
			user.EmailConfirmed = true;
			if (!await SaveNewAsync(user, () => _users.CreateAsync(user), ct)) throw new UserFacingException(TryAgain);
			return user;
		}

		private async Task<ApplicationUser> NewMemberAsync(string email, string? lastName, string? firstName, CancellationToken ct)
		{
			var now = TaiwanTime.Now;
			return new ApplicationUser
			{
				UserName = email.Trim(),
				Email = email.Trim(),
				LastName = Cut(lastName),
				FirstName = Cut(firstName),
				IsActive = true,
				MemberRankId = DefaultRank,
				CreatedDate = now,
				ActivationDate = now,
				ReferralCode = await NewReferralCodeAsync(ct)
			};
		}

		// Google 帳號的姓名可能比欄位長
		private static string Cut(string? name)
		{
			var text = (name ?? "").Trim();
			return text.Length > UserProfileRules.MaxNameLength ? text[..UserProfileRules.MaxNameLength] : text;
		}

		/// <returns>false 表示同一個信箱幾乎同時送出兩次，另一次已經建立</returns>
		private async Task<bool> SaveNewAsync(ApplicationUser user, Func<Task<IdentityResult>> create, CancellationToken ct)
		{
			try
			{
				return await _app.InTransactionAsync(async () =>
				{
					var result = await create();
					if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.DuplicateEmail))) return false;
					AccountEditor.Ensure(result);
					AccountEditor.Ensure(await _users.AddToRoleAsync(user, RoleNames.Member));
					return true;
				}, ct);
			}
			catch (Exception ex) when (SqlErrors.IsDuplicate(ex))
			{
				return false;
			}
			catch (Exception ex) when (SqlErrors.IsDeadlock(ex))
			{
				throw new UserFacingException(TryAgain);
			}
		}

		private async Task<string> NewReferralCodeAsync(CancellationToken ct)
		{
			while (true)
			{
				var code = "REF-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
				if (!await _users.Users.AnyAsync(u => u.ReferralCode == code, ct)) return code;
			}
		}

		private async Task CheckPasswordRulesAsync(string? password)
		{
			if (password?.Length > UserProfileRules.MaxPasswordLength) throw new UserFacingException($"密碼最多 {UserProfileRules.MaxPasswordLength} 字");
			foreach (var validator in _users.PasswordValidators)
				AccountEditor.Ensure(await validator.ValidateAsync(_users, new ApplicationUser(), password));
		}

		#endregion

		#region 驗證信箱

		public async Task ConfirmEmailAsync(MailLinkDto link)
		{
			var user = await FindByLinkAsync(link);
			// 收信軟體或使用者可能會打開同一個連結兩次
			if (user?.EmailConfirmed == true) return;
			if (user == null || !(await _users.ConfirmEmailAsync(user, Decode(link.Token))).Succeeded)
				throw new UserFacingException("連結已經失效，請重新登入，再按「重新寄送驗證信」");
		}

		public async Task ResendConfirmAsync(string? email)
		{
			var user = await FindAsync(email);
			if (user is { IsActive: true, EmailConfirmed: false }) await SendConfirmAsync(user);
		}

		private async Task SendConfirmAsync(ApplicationUser user)
		{
			var link = Link("/user/confirm-email", user, await _users.GenerateEmailConfirmationTokenAsync(user));
			_mailer.Send(user, "請完成 tHerd 帳號的信箱驗證", "謝謝您註冊 tHerd，請按下面的連結完成信箱驗證，之後就可以登入。", link, "完成信箱驗證");
		}

		#endregion

		#region 重設密碼

		public async Task ForgotPasswordAsync(string? email)
		{
			var user = await FindAsync(email);
			if (user is { IsActive: false }) SendDisabled(user);
			else if (user != null) await SendResetAsync(user, "重設 tHerd 帳號的密碼", "我們收到重設密碼的申請，請按下面的連結設定新密碼。連結一天內有效，用過一次就失效。");
		}

		private Task SendAlreadyRegisteredAsync(ApplicationUser user)
			=> SendResetAsync(user, "您已經有 tHerd 帳號", "剛才有人用這個信箱註冊，但您已經有帳號了，可以直接登入。如果忘記密碼，請按下面的連結設定新密碼。");

		private async Task SendResetAsync(ApplicationUser user, string subject, string message)
			=> _mailer.Send(user, subject, message, Link("/user/reset-password", user, await _users.GeneratePasswordResetTokenAsync(user)), "設定新密碼");

		// 只有收得到信的本人會知道，不會透露信箱有沒有註冊
		private void SendDisabled(ApplicationUser user)
		{
			if (UserProfileRules.IsDeletedEmail(user.Email)) return;
			_mailer.Send(user, "您的 tHerd 帳號已經停用", "這個帳號已經停用，不能登入，也不能重設密碼。有疑問請填客服表單。", _site.Url("/cs/ticket"), "填寫客服表單");
		}

		/// <summary>用信件連結設定新密碼；其他裝置都要重新登入</summary>
		public async Task ResetPasswordAsync(ResetPasswordDto dto)
		{
			await CheckPasswordRulesAsync(dto.NewPassword);
			var user = await FindByLinkAsync(dto);
			await _app.InTransactionAsync(async () =>
			{
				if (user is not { IsActive: true } || !(await _users.ResetPasswordByLinkAsync(user, Decode(dto.Token), dto.NewPassword!)).Succeeded)
					throw new UserFacingException("連結已經失效或用過了，請重新申請");

				// 收得到信就證明信箱是本人的
				user.EmailConfirmed = true;
				user.LockoutEnd = null;
				user.AccessFailedCount = 0;
				AccountEditor.Ensure(await _users.UpdateAsync(user));
				await _refreshTokens.RevokeAllForUserAsync(user.Id, "password reset by email link");
				return true;
			});
		}

		#endregion

		private async Task<ApplicationUser?> FindAsync(string? email)
		{
			if (UserProfileRules.CheckEmail(email) is { } error) throw new UserFacingException(error);
			return await _users.FindByEmailAsync(email!.Trim());
		}

		private async Task<ApplicationUser?> FindByLinkAsync(MailLinkDto link)
			=> string.IsNullOrEmpty(link.UserId) ? null : await _users.FindByIdAsync(link.UserId);

		// 放在「#」後面，不會送到伺服器，也就不會留在存取紀錄
		private string Link(string path, ApplicationUser user, string token)
			=> $"{_site.Url(path)}#userId={Uri.EscapeDataString(user.Id)}&token={WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token))}";

		private static string Decode(string? token)
		{
			try
			{
				return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token ?? ""));
			}
			catch (FormatException)
			{
				return "";
			}
		}
	}
}
