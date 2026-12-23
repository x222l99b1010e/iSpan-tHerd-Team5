using Microsoft.AspNetCore.Mvc;

namespace tHerdBackend.USER.Rcl.Areas.USER.Controllers
{
	internal static class AccountResults
	{
		/// <summary>有隨機密碼要轉交時的回應：前端顯示在可以複製的視窗裡，關掉就看不到了</summary>
		public static JsonResult SavedWithPassword(this Controller controller, string done, string password)
			=> controller.Json(new { success = true, message = $"{done}。密碼只顯示這一次，請複製後轉交：", password });
	}
}
