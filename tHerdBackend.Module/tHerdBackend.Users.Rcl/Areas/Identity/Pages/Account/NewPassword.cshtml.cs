using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Services.USER;

namespace tHerdBackend.USER.Rcl.Areas.Identity.Pages.Account
{
    /// <summary>密碼是管理員給的，換成自己的才能使用後台</summary>
    public class NewPasswordModel : PageModel
    {
        private readonly IMyAccountService _account;

        public NewPasswordModel(IMyAccountService account) => _account = account;

        [BindProperty]
        public NewPasswordDto Input { get; set; } = new();

        [BindProperty(SupportsGet = true)]
        public string? ReturnUrl { get; set; }

        /// <summary>在別的地方換過了，這裡的登入還是舊的</summary>
        public bool AlreadyChanged { get; private set; }

        public async Task<IActionResult> OnGetAsync()
        {
            ModelState.Clear();
            return await _account.HasHandedPasswordAsync() ? Page() : Leave();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid) return Page();
            try
            {
                return await _account.ReplaceHandedPasswordAsync(Input.NewPassword!) ? LocalRedirect(Url.SafeReturnUrl(ReturnUrl)) : Leave();
            }
            catch (UserFacingException ex)
            {
                ModelState.AddModelError(ex.Field == null ? "" : $"{nameof(Input)}.{ex.Field}", ex.Message);
                return Page();
            }
        }

        private IActionResult Leave()
        {
            AlreadyChanged = HandedPassword.IsIn(User);
            return AlreadyChanged ? Page() : LocalRedirect(Url.SafeReturnUrl(ReturnUrl));
        }
    }
}
