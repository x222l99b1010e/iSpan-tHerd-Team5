// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.DTOs.USER;

namespace tHerdBackend.USER.Rcl.Areas.Identity.Pages.Account
{
    [AllowAnonymous]
    public class AdminLoginModel : PageModel
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ILogger<AdminLoginModel> _logger;

        public AdminLoginModel(SignInManager<ApplicationUser> signInManager, ILogger<AdminLoginModel> logger)
        {
            _signInManager = signInManager;
            _logger = logger;
        }

        [BindProperty]
        public InputModel Input { get; set; }

        public class InputModel
        {
            [Required(ErrorMessage = "請填寫{0}。")]
            [EmailAddress(ErrorMessage = "電子郵件格式不正確。")]
            [Display(Name = "電子郵件")]
            public string Email { get; set; }

            [Required(ErrorMessage = "請填寫{0}。")]
            [DataType(DataType.Password)]
            [Display(Name = "密碼")]
            public string Password { get; set; }

            [Display(Name = "記住我")]
            public bool RememberMe { get; set; }
        }

        public async Task OnGetAsync()
        {
            // 清掉沒走完的外部登入，讓這次登入從頭開始
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        }

        public async Task<IActionResult> OnPostAsync(string returnUrl = null)
        {
            returnUrl = Url.SafeReturnUrl(returnUrl);
            if (!ModelState.IsValid) return Page();

            // 密碼錯誤會計入鎖定；停用或沒有員工角色的帳號由 StaffSignInManager 擋下，和密碼錯誤顯示同一個訊息
            // 記下是哪個帳號用；查不到帳號時 PasswordSignInAsync 會回失敗
            var account = (await _signInManager.UserManager.FindByNameAsync(Input.Email))?.UserNumberId;
            var result = await _signInManager.PasswordSignInAsync(Input.Email, Input.Password, Input.RememberMe, lockoutOnFailure: true);
            if (result.Succeeded)
            {
                _logger.LogInformation("員工 {UserNumberId} 登入成功", account);
                return LocalRedirect(returnUrl);
            }
            if (result.RequiresTwoFactor)
                return RedirectToPage("./LoginWith2fa", new { ReturnUrl = returnUrl, RememberMe = Input.RememberMe });
            if (result.IsLockedOut)
            {
                _logger.LogWarning("後台帳號 {UserNumberId} 因連續輸入錯誤密碼而鎖定", account);
                return RedirectToPage("./Lockout");
            }

            ModelState.AddModelError(string.Empty, "帳號或密碼錯誤。");
            return Page();
        }
    }
}
