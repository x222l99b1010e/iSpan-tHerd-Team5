using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Admin.Models;

namespace tHerdBackend.Admin.Controllers
{
    public class HomeController : Controller
    {
        /// <summary>
        /// 系統錯誤頁。沒登入也要看得到（登入頁本身也可能出錯）；原本的請求可能是 POST，所以不驗防偽
        /// </summary>
        [AllowAnonymous]
        [IgnoreAntiforgeryToken]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
            => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
