// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using tHerdBackend.Core.DTOs.USER;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;

namespace tHerdBackend.USER.Rcl.Areas.Identity.Pages.Account
{
	[AllowAnonymous]
	public class AdminLoginModel : PageModel
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ILogger<AdminLoginModel> _logger;

        public AdminLoginModel(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager, ILogger<AdminLoginModel> logger)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _logger = logger;
        }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        [BindProperty]
        public InputModel Input { get; set; }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        public IList<AuthenticationScheme> ExternalLogins { get; set; }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        public string ReturnUrl { get; set; }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        [TempData]
        public string ErrorMessage { get; set; }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        public class InputModel
        {
            /// <summary>
            ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
            ///     directly from your code. This API may change or be removed in future releases.
            /// </summary>
            [Required(ErrorMessage = "請填寫{0}。")]
            [EmailAddress(ErrorMessage = "Email 格式不正確。")]
			[Display(Name = "電子郵件")]
			public string Email { get; set; }

            /// <summary>
            ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
            ///     directly from your code. This API may change or be removed in future releases.
            /// </summary>
            [Required(ErrorMessage = "請填寫{0}。")]
            [DataType(DataType.Password)]
			[Display(Name = "密碼")]
			public string Password { get; set; }

            /// <summary>
            ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
            ///     directly from your code. This API may change or be removed in future releases.
            /// </summary>
            [Display(Name = "記住我")]
            public bool RememberMe { get; set; }
        }

		private string NormalizeReturnUrl(string returnUrl)
		{
			if (string.IsNullOrWhiteSpace(returnUrl))
				return Url.Content("~/");

			// 避免登入後導去登出頁、或導回登入頁造成困擾
			var badTargets = new[]
			{
		"/Identity/Account/Logout",
		"/Identity/Account/AdminLogin"
	};

			foreach (var bad in badTargets)
			{
				if (returnUrl.StartsWith(bad, StringComparison.OrdinalIgnoreCase))
					return Url.Content("~/");
			}

			// 只允許站內網址，避免 open redirect
			if (!Url.IsLocalUrl(returnUrl))
				return Url.Content("~/");

			return returnUrl;
		}

		private async Task<bool> CanUseBackOfficeAsync(ApplicationUser user)
		{
			if (!user.IsActive) return false;
			var roles = await _userManager.GetRolesAsync(user);
			return roles.Any(r => r != "Member");
		}

		public async Task OnGetAsync(string returnUrl = null)
        {
            if (!string.IsNullOrEmpty(ErrorMessage))
            {
                ModelState.AddModelError(string.Empty, ErrorMessage);
            }

            returnUrl ??= Url.Content("~/");

            // Clear the existing external cookie to ensure a clean login process
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

			//ReturnUrl = returnUrl;
			ReturnUrl = NormalizeReturnUrl(returnUrl);
		}

        public async Task<IActionResult> OnPostAsync(string returnUrl = null)
        {
            returnUrl ??= Url.Content("~/");

            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

            if (ModelState.IsValid)
            {
                // 後台只給員工登入：帳號要啟用，且至少有一個會員以外的角色（前後台共用帳號）
                var user = await _userManager.FindByNameAsync(Input.Email);
                if (user != null && !await CanUseBackOfficeAsync(user))
                {
                    _logger.LogWarning("Rejected admin login for inactive or non-staff account.");
                    ModelState.AddModelError(string.Empty, "帳號或密碼錯誤。");
                    return Page();
                }

                // This doesn't count login failures towards account lockout
                // To enable password failures to trigger account lockout, set lockoutOnFailure: true
                var result = await _signInManager.PasswordSignInAsync(Input.Email, Input.Password, Input.RememberMe, lockoutOnFailure: true);
                if (result.Succeeded)
                {
					//_logger.LogInformation("User logged in.");
					//return LocalRedirect(returnUrl);
					_logger.LogInformation("User logged in. RememberMe={Remember}", Input.RememberMe);
					return LocalRedirect(returnUrl);

				}
                if (result.RequiresTwoFactor)
                {
                    return RedirectToPage("./LoginWith2fa", new { ReturnUrl = returnUrl, RememberMe = Input.RememberMe });
                }
                if (result.IsLockedOut)
                {
                    _logger.LogWarning("User account locked out.");
                    return RedirectToPage("./Lockout");
                }
                else
                {
                    ModelState.AddModelError(string.Empty, "帳號或密碼錯誤。");
                    return Page();
                }
            }

            // If we got this far, something failed, redisplay form
            return Page();
        }
    }
}
