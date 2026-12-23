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
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Services.USER;
using tHerdBackend.USER.Rcl.Services;

namespace tHerdBackend.USER.Rcl.Areas.Identity.Pages.Account
{
    /// <summary>
    /// 寄出重設密碼的連結。不管帳號存不存在、有沒有寄成功，畫面都一樣，免得被拿來查誰有帳號；
    /// 實際結果寫在 log
    /// </summary>
    public class ForgotPasswordModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly AccountMailer _mailer;
        private readonly PasswordResetLink _resetLink;
        private readonly ILogger<ForgotPasswordModel> _logger;

        public ForgotPasswordModel(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            AccountMailer mailer,
            PasswordResetLink resetLink,
            ILogger<ForgotPasswordModel> logger)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _mailer = mailer;
            _resetLink = resetLink;
            _logger = logger;
        }

        [BindProperty]
        public InputModel Input { get; set; }

        public class InputModel
        {
            [Required(ErrorMessage = "請填寫{0}。")]
            [EmailAddress(ErrorMessage = "Email 格式不正確。")]
            [Display(Name = "電子郵件")]
            public string Email { get; set; }
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid) return Page();

            var user = await _userManager.FindByEmailAsync(Input.Email);
            // 只寄給能登入後台的帳號
            if (user != null && await _signInManager.CanSignInAsync(user) && await BuildResetLinkAsync(user) is { } link)
                _mailer.Send(user, "tHerd 後台：重設密碼", "我們收到重設 tHerd 後台密碼的申請，請按下面的連結設定新密碼。", link, "重設密碼");

            return RedirectToPage("./ForgotPasswordConfirmation");
        }

        private async Task<string> BuildResetLinkAsync(ApplicationUser user)
        {
            var baseUrl = _resetLink.BaseUrl(Request);
            if (baseUrl == null)
            {
                _logger.LogError("沒有設定 Auth:AdminPublicBaseUrl（後台對外網址），重設密碼信沒有寄出");
                return null;
            }
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
            return baseUrl + Url.Page("/Account/ResetPassword", pageHandler: null, values: new { area = "Identity", code });
        }
    }
}
