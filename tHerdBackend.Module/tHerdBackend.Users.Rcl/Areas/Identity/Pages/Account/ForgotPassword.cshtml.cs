// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System;
using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.DTOs.USER;

namespace tHerdBackend.USER.Rcl.Areas.Identity.Pages.Account
{
    /// <summary>
    /// 寄出重設密碼的連結。不管帳號存不存在、有沒有寄成功，畫面都一樣，免得被拿來查誰有帳號；
    /// 實際結果寫在 log
    /// </summary>
    public class ForgotPasswordModel : PageModel
    {
        private static readonly TimeSpan ResendInterval = TimeSpan.FromMinutes(1);

        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IEmailSender _emailSender;
        private readonly IMemoryCache _cache;
        private readonly IConfiguration _config;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<ForgotPasswordModel> _logger;

        public ForgotPasswordModel(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IEmailSender emailSender,
            IMemoryCache cache,
            IConfiguration config,
            IWebHostEnvironment env,
            ILogger<ForgotPasswordModel> logger)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _emailSender = emailSender;
            _cache = cache;
            _config = config;
            _env = env;
            _logger = logger;
        }

        [BindProperty]
        public InputModel Input { get; set; }

        public class InputModel
        {
            [Required(ErrorMessage = "請填寫{0}。")]
            [EmailAddress(ErrorMessage = "Email 格式不正確。")]
            public string Email { get; set; }
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid) return Page();

            var user = await _userManager.FindByEmailAsync(Input.Email);
            // 只寄給能登入後台的帳號；同一個帳號一分鐘內只寄一封。
            // 寄信不等它完成：等的話，有帳號的回應會明顯比較慢，等於洩漏帳號存不存在
            if (user != null && await _signInManager.CanSignInAsync(user) && TryReserve(user))
            {
                var link = await BuildResetLinkAsync(user);
                if (link != null) _ = SendResetLinkAsync(user.Email, user.UserNumberId, link);
            }

            return RedirectToPage("./ForgotPasswordConfirmation");
        }

        private bool TryReserve(ApplicationUser user)
        {
            var key = "forgot-password:" + user.Id;
            if (_cache.TryGetValue(key, out _)) return false;
            _cache.Set(key, true, ResendInterval);
            return true;
        }

        private async Task SendResetLinkAsync(string email, int userNumberId, string link)
        {
            try
            {
                await _emailSender.SendEmailAsync(
                    email,
                    "tHerd 後台：重設密碼",
                    $"<p>我們收到重設 tHerd 後台密碼的申請，請按下面的連結設定新密碼：</p>" +
                    $"<p><a href='{HtmlEncoder.Default.Encode(link)}'>重設密碼</a></p>" +
                    $"<p>如果不是您申請的，請忽略這封信，密碼不會改變。</p>");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "重設密碼信寄送失敗 UserNumberId={UserNumberId}", userNumberId);
            }
        }

        // 連結用設定好的後台網址。請求的 Host 可以偽造，拿來組連結會把重設碼送到別人的網站；只有本機開發才用請求的網址
        private async Task<string> BuildResetLinkAsync(ApplicationUser user)
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
            var path = Url.Page("/Account/ResetPassword", pageHandler: null, values: new { area = "Identity", code });
            var baseUrl = _config["Auth:AdminPublicBaseUrl"];
            if (!string.IsNullOrWhiteSpace(baseUrl)) return baseUrl.TrimEnd('/') + path;
            if (_env.IsDevelopment()) return $"{Request.Scheme}://{Request.Host}{path}";

            _logger.LogError("沒有設定 Auth:AdminPublicBaseUrl（後台對外網址），重設密碼信沒有寄出");
            return null;
        }
    }
}
