using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.USER;

namespace tHerdBackend.USER.Rcl.Services
{
	/// <summary>
	/// 後台的登入：帳號要啟用中，且至少有一個員工角色（前後台共用帳號，會員不能進後台）。
	/// 密碼、驗證器、復原碼每一步都會經過這個檢查，登入到一半被停用也進不來
	/// </summary>
	public class StaffSignInManager : SignInManager<ApplicationUser>
	{
		private readonly ApplicationDbContext _app;

		public StaffSignInManager(
			ApplicationDbContext app,
			UserManager<ApplicationUser> userManager,
			IHttpContextAccessor contextAccessor,
			IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory,
			IOptions<IdentityOptions> optionsAccessor,
			ILogger<SignInManager<ApplicationUser>> logger,
			IAuthenticationSchemeProvider schemes,
			IUserConfirmation<ApplicationUser> confirmation)
			: base(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
		{
			_app = app;
		}

		public override async Task<bool> CanSignInAsync(ApplicationUser user)
			=> user.IsActive
			   && RoleNames.IsStaff(await UserManager.GetRolesAsync(user))
			   && await base.CanSignInAsync(user);

		public override Task<SignInResult> CheckPasswordSignInAsync(ApplicationUser user, string password, bool lockoutOnFailure)
			=> _app.InTurnAsync(user, () => base.CheckPasswordSignInAsync(user, password, lockoutOnFailure));

		public override async Task<SignInResult> TwoFactorAuthenticatorSignInAsync(string code, bool isPersistent, bool rememberClient)
			=> await GetTwoFactorAuthenticationUserAsync() is { } user
				? await _app.InTurnAsync(user, () => base.TwoFactorAuthenticatorSignInAsync(code, isPersistent, rememberClient))
				: SignInResult.Failed;

		public override async Task<SignInResult> TwoFactorRecoveryCodeSignInAsync(string recoveryCode)
			=> await GetTwoFactorAuthenticationUserAsync() is { } user
				? await _app.InTurnAsync(user, () => RedeemRecoveryCodeAsync(user, recoveryCode))
				: SignInResult.Failed;

		/// <summary>內建的復原碼登入不檢查帳號狀態，輸錯也不計次，和驗證碼的做法補成一樣</summary>
		private async Task<SignInResult> RedeemRecoveryCodeAsync(ApplicationUser user, string recoveryCode)
		{
			if (await PreSignInCheck(user) is { } refused) return refused;
			var result = await base.TwoFactorRecoveryCodeSignInAsync(TwoFactorService.AsRecoveryCode(recoveryCode));
			if (result.Succeeded) return result;

			AccountEditor.Ensure(await UserManager.AccessFailedAsync(user));
			return await UserManager.IsLockedOutAsync(user) ? SignInResult.LockedOut : result;
		}
	}
}
