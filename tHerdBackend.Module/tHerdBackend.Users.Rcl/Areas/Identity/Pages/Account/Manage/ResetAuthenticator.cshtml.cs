// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;

namespace tHerdBackend.USER.Rcl.Areas.Identity.Pages.Account.Manage
{
    public class ResetAuthenticatorModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IRefreshTokenService _refreshTokens;
        private readonly ILogger<ResetAuthenticatorModel> _logger;

        public ResetAuthenticatorModel(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IRefreshTokenService refreshTokens,
            ILogger<ResetAuthenticatorModel> logger)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _refreshTokens = refreshTokens;
            _logger = logger;
        }

        [BindProperty]
        [Required(ErrorMessage = "請填寫{0}。")]
        [DataType(DataType.Password)]
        [Display(Name = "目前密碼")]
        public string Password { get; set; }

        [TempData]
        public string StatusMessage { get; set; }

        public async Task<IActionResult> OnGet()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound("找不到這個帳號。");
            }

            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound("找不到這個帳號。");
            }

            if (!ModelState.IsValid) return Page();
            // 離開座位沒鎖螢幕時，不能讓別人直接關掉雙因素驗證；輸錯會計入帳號鎖定
            if (!(await _signInManager.CheckPasswordSignInAsync(user, Password, lockoutOnFailure: true)).Succeeded)
            {
                ModelState.AddModelError(nameof(Password), "密碼不正確，或帳號因連續輸錯而暫時鎖定。");
                return Page();
            }

            await _userManager.SetTwoFactorEnabledAsync(user, false);
            await _userManager.ResetAuthenticatorKeyAsync(user);
            // 前後台共用帳號，前台的登入也一起失效
            await _refreshTokens.RevokeAllForUserAsync(user.Id, "two-factor reset");
            _logger.LogInformation("員工 {UserNumberId} 重設驗證器金鑰", user.UserNumberId);

            await _signInManager.RefreshSignInAsync(user);
            StatusMessage = "驗證器金鑰已重設，請用新金鑰重新設定。";

            return RedirectToPage("./EnableAuthenticator");
        }
    }
}
