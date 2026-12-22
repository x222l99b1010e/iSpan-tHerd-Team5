using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.Web_Datatables;

namespace tHerdBackend.UIKit.Rcl.Infrastructure
{
	/// <summary>後台背景請求的固定回應格式，前端由 tHerd.post、tHerd.dialog 處理</summary>
	public static class AdminResults
	{
		/// <summary>DataTables 伺服器分頁的一頁資料</summary>
		public static JsonResult ListPage<T>(this Controller controller, ListQuery list, int total, int filtered, IEnumerable<T> rows, IReadOnlyDictionary<string, int>? counts = null)
			=> controller.Json(new DataTableResponse<T>(list.Draw, total, filtered, rows, counts));

		public static JsonResult Saved(this Controller controller, string message)
			=> controller.Json(new { success = true, message });

		/// <summary>表單檢查沒過：前端把訊息標在欄位下方，視窗與已填的內容都留著</summary>
		public static IActionResult InvalidForm(this Controller controller)
		{
			var errors = controller.ModelState
				.SelectMany(field => field.Value!.Errors.Select(error => new FieldError(field.Key, error.ErrorMessage)))
				.ToList();
			return controller.BadRequest(new
			{
				success = false,
				message = string.Join('\n', errors.Select(e => e.Message).Distinct()),
				errors
			});
		}
	}
}
