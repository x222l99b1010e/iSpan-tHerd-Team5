using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;

namespace tHerdBackend.USER.Rcl.Services
{
	/// <summary>
	/// 後台的登入：帳號要啟用中，且至少有一個員工角色（前後台共用帳號，會員不能進後台）。
	/// 密碼、驗證器、復原碼每一步都會經過這個檢查，登入到一半被停用也進不來
	/// </summary>
	public class StaffSignInManager : SignInManager<ApplicationUser>
	{
		public StaffSignInManager(
			UserManager<ApplicationUser> userManager,
			IHttpContextAccessor contextAccessor,
			IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory,
			IOptions<IdentityOptions> optionsAccessor,
			ILogger<SignInManager<ApplicationUser>> logger,
			IAuthenticationSchemeProvider schemes,
			IUserConfirmation<ApplicationUser> confirmation)
			: base(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
		{
		}

		public override async Task<bool> CanSignInAsync(ApplicationUser user)
			=> user.IsActive
			   && RoleNames.IsStaff(await UserManager.GetRolesAsync(user))
			   && await base.CanSignInAsync(user);
	}
}
