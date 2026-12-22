using Microsoft.AspNetCore.Mvc;

namespace tHerdBackend.USER.Rcl.Areas.Identity.Pages.Account
{
    public static class ReturnUrlExtensions
    {
        private const string LoginPages = "/Identity/Account/";

        /// <summary>
        /// 登入後要回去的網址：只接受站內網址，也不回登入、登出這些帳號頁；不合格就回首頁。
        /// 登入流程的每一步都用這個方法，網址參數被改過也不會出錯
        /// </summary>
        public static string SafeReturnUrl(this IUrlHelper url, string? returnUrl)
        {
            var valid = !string.IsNullOrWhiteSpace(returnUrl)
                && url.IsLocalUrl(returnUrl)
                && !(returnUrl.StartsWith(LoginPages, StringComparison.OrdinalIgnoreCase)
                     && !returnUrl.StartsWith(LoginPages + "Manage/", StringComparison.OrdinalIgnoreCase));
            return valid ? returnUrl! : url.Content("~/");
        }
    }
}
