using Microsoft.AspNetCore.Mvc;

namespace tHerdBackend.SYS.Rcl.Areas.SYS.Controllers
{
	/// <summary>上傳已併入圖片管理；選單上的「上傳測試」還在，點了改開圖片管理</summary>
	[Area("SYS")]
	public class UploadTestController : Controller
	{
		[HttpGet]
		public IActionResult Index() => RedirectToAction("Index", "Images");
	}
}
