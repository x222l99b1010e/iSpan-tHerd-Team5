// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System;
using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Services.USER;

namespace tHerdBackend.USER.Rcl.Areas.Identity.Pages.Account
{
    public class ResetPasswordModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IRefreshTokenService _refreshTokens;

        public ResetPasswordModel(UserManager<ApplicationUser> userManager, IRefreshTokenService refreshTokens)
        {
            _userManager = userManager;
            _refreshTokens = refreshTokens;
        }

        [BindProperty]
        public InputModel Input { get; set; }

        /// <summary>連結不完整或解不開，畫面改成請使用者重新申請</summary>
        public bool InvalidLink { get; private set; }

        public class InputModel
        {
            [Required(ErrorMessage = "請填寫{0}。")]
            [EmailAddress(ErrorMessage = "Email 格式不正確。")]
            [Display(Name = "電子郵件")]
            public string Email { get; set; }

            [Required(ErrorMessage = "請填寫{0}。")]
            [StringLength(100, ErrorMessage = "{0}最多 {1} 個字元。")]
            [RegularExpression(UserProfileRules.PasswordPattern, ErrorMessage = UserProfileRules.PasswordHint)]
            [DataType(DataType.Password)]
            [Display(Name = "新密碼")]
            public string Password { get; set; }

            [DataType(DataType.Password)]
            [Display(Name = "再輸入一次新密碼")]
            [Compare("Password", ErrorMessage = "兩次輸入的密碼不一致。")]
            public string ConfirmPassword { get; set; }

            [Required]
            public string Code { get; set; }
        }

        public IActionResult OnGet(string code = null)
        {
            try
            {
                Input = new InputModel { Code = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code ?? string.Empty)) };
            }
            catch (FormatException)
            {
                Input = new InputModel();
            }
            InvalidLink = string.IsNullOrEmpty(Input.Code);
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            InvalidLink = string.IsNullOrEmpty(Input?.Code);
            if (InvalidLink || !ModelState.IsValid) return Page();

            // 帳號不存在也顯示完成，不讓人查出誰有帳號
            var user = await _userManager.FindByEmailAsync(Input.Email);
            if (user == null) return RedirectToPage("./ResetPasswordConfirmation");

            var result = await _userManager.ResetPasswordByLinkAsync(user, Input.Code, Input.Password);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                    ModelState.AddModelError(string.Empty, error.Description);
                return Page();
            }

            // 前後台共用帳號：後台的登入由 SecurityStamp 失效，前台的 refresh token 要另外撤銷
            await _refreshTokens.RevokeAllForUserAsync(user.Id, "password reset by email link");
            return RedirectToPage("./ResetPasswordConfirmation");
        }
    }
}
