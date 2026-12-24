using Microsoft.AspNetCore.Mvc;

namespace tHerdBackend.Admin.Infrastructure.Auth
{
	/// <summary>不讓人進某一頁時共用：開頁面的導到別頁，背景請求回 403 與說明</summary>
	internal static class AccessRequests
	{
		/// <summary>瀏覽器開頁面：Sec-Fetch-Mode 是 navigate；沒帶這個標頭的舊瀏覽器就看是不是要 HTML</summary>
		public static bool IsPage(this HttpRequest request)
		{
			if (!HttpMethods.IsGet(request.Method)) return false;
			var mode = request.Headers["Sec-Fetch-Mode"].ToString();
			if (!string.IsNullOrEmpty(mode)) return mode.Equals("navigate", StringComparison.OrdinalIgnoreCase);
			return request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase)
				&& !request.Headers.ContainsKey("X-Requested-With");
		}

		public static JsonResult Refused(string message)
			=> new(new { ok = false, message }) { StatusCode = StatusCodes.Status403Forbidden };
	}
}
