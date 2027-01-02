#nullable disable

using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Services.USER;

namespace tHerdBackend.USER.Rcl.Areas.Identity.Pages.Account.Manage
{
    /// <summary>換一批復原碼。復原碼等於驗證器，要輸入目前密碼，離開座位沒鎖螢幕時別人才拿不走</summary>
    public class GenerateRecoveryCodesModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly TwoFactorService _twoFactor;

        public GenerateRecoveryCodesModel(UserManager<ApplicationUser> userManager, TwoFactorService twoFactor)
        {
            _userManager = userManager;
            _twoFactor = twoFactor;
        }

        [TempData]
        public string[] RecoveryCodes { get; set; }

        [TempData]
        public string StatusMessage { get; set; }

        public async Task<IActionResult> OnGetAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound("找不到這個帳號。");
            return user.TwoFactorEnabled ? Page() : NotEnabled();
        }

        public async Task<IActionResult> OnPostAsync(string password)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound("找不到這個帳號。");
            if (!user.TwoFactorEnabled) return NotEnabled();

            try
            {
                RecoveryCodes = (await _twoFactor.RenewRecoveryCodesAsync(user, password)).ToArray();
            }
            catch (UserFacingException ex)
            {
                ModelState.Clear();
                ModelState.AddModelError(nameof(password), ex.Message);
                return Page();
            }
            StatusMessage = "已產生新的復原碼，舊的都不能用了。";
            return RedirectToPage("./ShowRecoveryCodes");
        }

        private IActionResult NotEnabled()
        {
            StatusMessage = "錯誤：要先啟用雙因素驗證才能產生復原碼。";
            return RedirectToPage("./TwoFactorAuthentication");
        }
    }
}
