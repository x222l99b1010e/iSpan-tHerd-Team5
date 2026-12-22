// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.DTOs.USER;

namespace tHerdBackend.USER.Rcl.Areas.Identity.Pages.Account
{
    [AllowAnonymous]
    public class LoginWith2faModel : PageModel
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ILogger<LoginWith2faModel> _logger;

        public LoginWith2faModel(SignInManager<ApplicationUser> signInManager, ILogger<LoginWith2faModel> logger)
        {
            _signInManager = signInManager;
            _logger = logger;
        }

        [BindProperty]
        public InputModel Input { get; set; }

        // 這兩個值跟著網址走，驗證碼打錯重新顯示時也要保留
        [BindProperty(SupportsGet = true)]
        public bool RememberMe { get; set; }

        [BindProperty(SupportsGet = true)]
        public string ReturnUrl { get; set; }

        public class InputModel
        {
            [Required(ErrorMessage = "請填寫{0}。")]
            [StringLength(7, ErrorMessage = "{0}長度需為 {2} 到 {1} 個字元。", MinimumLength = 6)]
            [DataType(DataType.Text)]
            [Display(Name = "驗證碼")]
            public string TwoFactorCode { get; set; }

            [Display(Name = "記住這台裝置")]
            public bool RememberMachine { get; set; }
        }

        public async Task<IActionResult> OnGetAsync()
        {
            ModelState.Clear();
            ReturnUrl = Url.SafeReturnUrl(ReturnUrl);

            // 沒先過密碼那一步就直接開網址，或停留太久：回登入頁重來
            if (await _signInManager.GetTwoFactorAuthenticationUserAsync() == null)
                return RedirectToPage("./AdminLogin", new { ReturnUrl });
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            ModelState.Remove(nameof(ReturnUrl));
            ReturnUrl = Url.SafeReturnUrl(ReturnUrl);
            if (!ModelState.IsValid) return Page();

            var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
            if (user == null) return RedirectToPage("./AdminLogin", new { ReturnUrl });

            var code = Input.TwoFactorCode.Replace(" ", string.Empty).Replace("-", string.Empty);
            var result = await _signInManager.TwoFactorAuthenticatorSignInAsync(code, RememberMe, Input.RememberMachine);
            if (result.Succeeded)
            {
                _logger.LogInformation("員工 {UserNumberId} 以驗證器登入", user.UserNumberId);
                return LocalRedirect(ReturnUrl);
            }
            if (result.IsLockedOut) return RedirectToPage("./Lockout");
            if (result.IsNotAllowed) return RedirectToPage("./AdminLogin", new { ReturnUrl });

            _logger.LogWarning("員工 {UserNumberId} 輸入的驗證碼不正確", user.UserNumberId);
            ModelState.AddModelError(string.Empty, "驗證碼不正確。");
            return Page();
        }
    }
}
