using Microsoft.AspNetCore.Mvc;

namespace tHerdBackend.CS.Rcl.Areas.CS.Controllers
{
	/// <summary>儀表板頁面，資料由 DashboardApiController 提供</summary>
	[Area("CS")]
	public class DashboardController : Controller
	{
		[HttpGet]
		public IActionResult Index() => View();
	}
}
