#nullable disable

using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Services.USER;

namespace tHerdBackend.USER.Rcl.Areas.Identity.Pages.Account.Manage
{
    /// <summary>
    /// 設定或更換驗證器：先輸入目前密碼才換一把新金鑰，再輸入驗證器上的驗證碼完成啟用。
    /// 金鑰只在換的那一次給，離開座位沒鎖螢幕時，別人打開這一頁也看不到
    /// </summary>
    public class EnableAuthenticatorModel : PageModel
    {
        private const string Issuer = "tHerd 後台";

        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly TwoFactorService _twoFactor;
        private readonly IRefreshTokenService _refreshTokens;

        public EnableAuthenticatorModel(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            TwoFactorService twoFactor,
            IRefreshTokenService refreshTokens)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _twoFactor = twoFactor;
            _refreshTokens = refreshTokens;
        }

        /// <summary>已經啟用，這次是換驗證器</summary>
        public bool IsReplacing { get; private set; }

        /// <summary>要給驗證器掃描的金鑰，還沒輸入密碼時是空的。輸錯驗證碼要再顯示一次，用畫面送回來的，不從資料庫讀</summary>
        [BindProperty]
        public string SharedKey { get; set; }

        [BindProperty]
        public string AuthenticatorUri { get; set; }

        [TempData]
        public string[] RecoveryCodes { get; set; }

        [TempData]
        public string StatusMessage { get; set; }

        public async Task<IActionResult> OnGetAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound("找不到這個帳號。");

            IsReplacing = user.TwoFactorEnabled;
            return Page();
        }

        public async Task<IActionResult> OnPostStartAsync(string password)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound("找不到這個帳號。");

            IsReplacing = user.TwoFactorEnabled;
            ModelState.Clear();
            try
            {
                var setup = await _twoFactor.RestartSetupAsync(user, password, Issuer);
                (SharedKey, AuthenticatorUri) = (setup.SharedKey, setup.AuthenticatorUri);
            }
            catch (UserFacingException ex)
            {
                (SharedKey, AuthenticatorUri) = (null, null);
                ModelState.AddModelError(nameof(password), ex.Message);
                return Page();
            }
            await KeepSignedInAsync(user, "two-factor setup started");
            return Page();
        }

        public async Task<IActionResult> OnPostEnableAsync(string code)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound("找不到這個帳號。");

            try
            {
                RecoveryCodes = (await _twoFactor.EnableAsync(user, code)).ToArray();
            }
            catch (UserFacingException ex)
            {
                ModelState.Clear();
                ModelState.AddModelError(nameof(code), ex.Message);
                return Page();
            }
            await KeepSignedInAsync(user, "two-factor enabled");
            StatusMessage = "驗證器設定完成。";
            return RedirectToPage("./ShowRecoveryCodes");
        }

        /// <summary>改兩步驟驗證會讓所有登入失效：前台的一起撤銷，這次的登入換成新的</summary>
        private async Task KeepSignedInAsync(ApplicationUser user, string reason)
        {
            await _refreshTokens.RevokeAllForUserAsync(user.Id, reason);
            await _signInManager.RefreshSignInAsync(user);
        }
    }
}
