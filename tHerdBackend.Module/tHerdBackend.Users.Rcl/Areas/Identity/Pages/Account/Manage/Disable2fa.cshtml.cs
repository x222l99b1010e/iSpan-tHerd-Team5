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
    public class Disable2faModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IRefreshTokenService _refreshTokens;
        private readonly ILogger<Disable2faModel> _logger;

        public Disable2faModel(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IRefreshTokenService refreshTokens,
            ILogger<Disable2faModel> logger)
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

            if (!await _userManager.GetTwoFactorEnabledAsync(user))
            {
                StatusMessage = "錯誤：兩步驟驗證目前沒有啟用。";
                return RedirectToPage("./TwoFactorAuthentication");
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
            // 離開座位沒鎖螢幕時，不能讓別人直接關掉兩步驟驗證；輸錯會計入帳號鎖定
            if (!(await _signInManager.CheckPasswordSignInAsync(user, Password, lockoutOnFailure: true)).Succeeded)
            {
                ModelState.AddModelError(nameof(Password), "密碼不正確，或帳號因連續輸錯而暫時鎖定。");
                return Page();
            }

            var disable2faResult = await _userManager.SetTwoFactorEnabledAsync(user, false);
            if (!disable2faResult.Succeeded)
            {
                StatusMessage = "錯誤：停用兩步驟驗證失敗，請稍後再試。";
                return RedirectToPage("./TwoFactorAuthentication");
            }

            // 前後台共用帳號，前台的登入也一起失效
            await _refreshTokens.RevokeAllForUserAsync(user.Id, "two-factor disabled");
            // 停用會讓目前的登入失效，換發新的，本人不用重新登入
            await _signInManager.RefreshSignInAsync(user);
            _logger.LogInformation("員工 {UserNumberId} 停用兩步驟驗證", user.UserNumberId);
            StatusMessage = "已停用兩步驟驗證；要再啟用請重新設定驗證器。";
            return RedirectToPage("./TwoFactorAuthentication");
        }
    }
}
