using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.USER
{
	/// <summary>
	/// 員工管理、會員管理、個人資料共用：改帳號資料、密碼與登入狀態。
	/// Identity 不接受時一律丟 UserFacingException，並指出是哪一欄
	/// </summary>
	public class AccountEditor
	{
		private const int TempPasswordLength = 12;

		private readonly ApplicationDbContext _app;
		private readonly UserManager<ApplicationUser> _users;
		private readonly IRefreshTokenService _refreshTokens;
		private readonly ICurrentUser _me;
		private readonly ILogger<AccountEditor> _logger;

		public AccountEditor(ApplicationDbContext app, UserManager<ApplicationUser> users, IRefreshTokenService refreshTokens,
			ICurrentUser me, ILogger<AccountEditor> logger)
		{
			_app = app;
			_users = users;
			_refreshTokens = refreshTokens;
			_me = me;
			_logger = logger;
		}

		public static void EnsureVersion(ApplicationUser user, string? version)
		{
			if (user.ConcurrencyStamp != version) throw new UserFacingException(UserFacingException.ChangedByOthers);
		}

		/// <summary>把表單的個人資料寫進帳號（還沒存檔）；回傳登入帳號有沒有改到，有改到就要讓舊的登入失效</summary>
		public static bool Apply(ApplicationUser user, AccountProfileDto form)
		{
			Require(UserProfileRules.CheckGender(form.Gender, user.Gender), nameof(form.Gender));
			user.LastName = NameOf(user, user.LastName, form.LastName, UserProfileRules.CheckLastName, nameof(form.LastName));
			user.FirstName = NameOf(user, user.FirstName, form.FirstName, UserProfileRules.CheckFirstName, nameof(form.FirstName));
			user.PhoneNumber = Clean(form.PhoneNumber);
			if (Clean(form.Gender) is { } gender) user.Gender = gender;
			user.BirthDate = form.BirthDate;
			user.Address = Clean(form.Address);
			return SetEmail(user, form.Email!);
		}

		/// <summary>
		/// 姓和名必填。例外是原本就空白的帳號（用 Google 註冊、沒有給姓）可以維持空白，
		/// 不然這位會員的其他資料和黑名單都存不了
		/// </summary>
		private static string NameOf(ApplicationUser user, string? current, string? value, Func<string?, string?> check, string field)
		{
			var isKeptBlank = user.UserNumberId > 0 && current == "" && string.IsNullOrWhiteSpace(value);
			if (!isKeptBlank) Require(check(value), field);
			return value?.Trim() ?? "";
		}

		public static bool IsNewEmail(ApplicationUser user, string email)
			=> !string.Equals(user.Email, email.Trim(), StringComparison.OrdinalIgnoreCase);

		/// <summary>清單上直接改的單一欄位（還沒存檔）；回傳登入帳號有沒有改到</summary>
		public static bool ApplyField(ApplicationUser user, string? field, string? value)
		{
			switch (field)
			{
				case nameof(AccountProfileDto.LastName):
					Require(UserProfileRules.CheckLastName(value));
					user.LastName = value!.Trim();
					return false;
				case nameof(AccountProfileDto.FirstName):
					Require(UserProfileRules.CheckFirstName(value));
					user.FirstName = value!.Trim();
					return false;
				case nameof(AccountProfileDto.PhoneNumber):
					Require(UserProfileRules.CheckPhone(value));
					user.PhoneNumber = Clean(value);
					return false;
				case nameof(AccountProfileDto.Email):
					Require(UserProfileRules.CheckEmail(value));
					return SetEmail(user, value!);
				default:
					throw new UserFacingException("這個欄位不能在清單上修改");
			}
		}

		/// <summary>啟用或停用（還沒存檔）；回傳是不是由啟用改成停用，是的話要讓舊的登入失效</summary>
		public static bool ApplyActive(ApplicationUser user, bool isActive)
		{
			var deactivated = user.IsActive && !isActive;
			user.IsActive = isActive;
			if (isActive) user.ActivationDate ??= TaiwanTime.Now;
			return deactivated;
		}

		public async Task SaveAsync(ApplicationUser user, string action)
		{
			user.Reviser = _me.UserNumberId;
			user.RevisedDate = TaiwanTime.Now;
			Ensure(await _users.UpdateAsync(user));
			Log(user, action);
		}

		/// <summary>新增帳號並給一個角色，回傳隨機產生的初始密碼</summary>
		public Task<string> CreateAsync(AccountProfileDto form, string role, CancellationToken ct)
			=> _app.InTransactionAsync(async () =>
			{
				var now = TaiwanTime.Now;
				var user = new ApplicationUser
				{
					Gender = UserProfileRules.DefaultGender,
					IsActive = true,
					CreatedDate = now,
					ActivationDate = now,
					EmailConfirmed = true,
					Creator = _me.UserNumberId
				};
				Apply(user, form);
				if (role == RoleNames.Member) user.ReferralCode = await ReferralCodes.NewAsync(_users, ct);

				var password = TempPassword.Generate(TempPasswordLength);
				Ensure(await _users.CreateAsync(user, password));
				Ensure(await _users.AddToRoleAsync(user, role));
				if (role != RoleNames.Member) await _users.MarkHandedPasswordAsync(user);
				Log(user, $"新增（角色 {role}）");
				return password;
			}, ct);

		/// <summary>管理員換掉密碼：多半是忘記密碼、輸錯被鎖住才來重設，一併解除鎖定，並登出所有裝置</summary>
		public async Task SetPasswordAsync(ApplicationUser user, string password)
		{
			var token = await _users.GeneratePasswordResetTokenAsync(user);
			Ensure(await _users.ResetPasswordAsync(user, token, password)); // 會更新 SecurityStamp
			await UnlockAsync(user);
			await _refreshTokens.RevokeAllForUserAsync(user.Id, "password reset by admin");
			Log(user, "重設密碼");
		}

		public async Task<string> ResetPasswordAsync(ApplicationUser user)
		{
			var password = TempPassword.Generate(TempPasswordLength);
			await SetPasswordAsync(user, password);
			return password;
		}

		/// <summary>管理員關閉兩步驟驗證：多半是手機遺失、試錯驗證碼被鎖住，一併解除鎖定，並登出所有裝置</summary>
		public async Task CloseTwoFactorAsync(ApplicationUser user)
		{
			Ensure(await _users.SetTwoFactorEnabledAsync(user, false));
			Ensure(await _users.ResetAuthenticatorKeyAsync(user));
			await UnlockAsync(user);
			await SignOutAsync(user, "two-factor reset by admin");
			Log(user, "關閉兩步驟驗證");
		}

		/// <summary>
		/// 換了電子郵件之後呼叫：綁定過的 Google 登入一併解除，不然原本信箱的人還能用 Google 登進來；
		/// 新信箱的人下次用 Google 登入會重新綁定
		/// </summary>
		public async Task ChangeLoginAsync(ApplicationUser user, string reason)
		{
			await _app.UserLogins.Where(l => l.UserId == user.Id).ExecuteDeleteAsync();
			await SignOutAsync(user, reason);
		}

		/// <summary>讓目前的登入失效：更新 SecurityStamp（後台 cookie 一分鐘內失效），並撤銷前台的 refresh token</summary>
		public async Task SignOutAsync(ApplicationUser user, string reason)
		{
			Ensure(await _users.UpdateSecurityStampAsync(user));
			await _refreshTokens.RevokeAllForUserAsync(user.Id, reason);
		}

		private async Task UnlockAsync(ApplicationUser user)
		{
			// 沒有開啟鎖定功能的帳號本來就不會被鎖，設定解鎖時間反而會回錯誤
			if (user.LockoutEnabled) Ensure(await _users.SetLockoutEndDateAsync(user, null));
			Ensure(await _users.ResetAccessFailedCountAsync(user));
		}

		public void Log(ApplicationUser user, string action)
			=> _logger.LogInformation("帳號管理：{Operator} 對 {Target} {Action}", _me.UserNumberId, user.UserNumberId, action);

		public static void Ensure(IdentityResult result)
		{
			if (result.Succeeded) return;
			// Email 就是登入帳號，重複時兩個錯誤講的是同一件事
			var errors = result.Errors.ToList();
			if (errors.Any(e => e.Code == nameof(IdentityErrorDescriber.DuplicateEmail)))
				errors.RemoveAll(e => e.Code == nameof(IdentityErrorDescriber.DuplicateUserName));
			throw new UserFacingException(string.Join("；", errors.Select(e => e.Description.TrimEnd('。'))), FieldOf(errors[0].Code));
		}

		private static string? FieldOf(string code) => code switch
		{
			nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)
				or nameof(IdentityErrorDescriber.InvalidEmail) or nameof(IdentityErrorDescriber.InvalidUserName) => nameof(AccountProfileDto.Email),
			nameof(IdentityErrorDescriber.PasswordMismatch) => nameof(MyPasswordDto.OldPassword),
			nameof(IdentityErrorDescriber.DuplicateRoleName) or nameof(IdentityErrorDescriber.InvalidRoleName) => nameof(RoleEditDto.Name),
			_ when code.StartsWith("Password", StringComparison.Ordinal) => nameof(NewPasswordDto.NewPassword),
			_ => null
		};

		private static bool SetEmail(ApplicationUser user, string email)
		{
			var changed = IsNewEmail(user, email);
			user.Email = user.UserName = email.Trim();
			return changed;
		}

		private static void Require(string? error, string? field = null)
		{
			if (error != null) throw new UserFacingException(error, field);
		}

		private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
	}
}
