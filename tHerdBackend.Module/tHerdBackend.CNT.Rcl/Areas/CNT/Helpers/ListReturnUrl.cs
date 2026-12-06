using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace tHerdBackend.CNT.Rcl.Helpers
{
	/// <summary>
	/// 記住列表頁目前的查詢條件（頁碼、每頁筆數、篩選、排序），
	/// 讓新增、編輯、檢視、刪除之後都能回到原本那一頁，並標示剛剛處理的那一筆。
	/// 條件存在 cookie 裡，所以中間經過幾個頁面（例如編輯文章時新增區塊）也不會遺失。
	/// </summary>
	public static class ListReturnUrl
	{
		private const string CookiePrefix = "cnt-list-";

		/// <summary>在列表頁 (Index) 呼叫：記住這次的查詢字串</summary>
		public static void Remember(HttpContext context, string controller)
		{
			// cookie 路徑比對分大小寫，設 "/CNT" 時從 /cnt/... 進來就讀不到，所以用 "/"（名稱已有 cnt-list- 前綴）。
			// 先刪掉舊版留下的 /CNT 路徑 cookie，免得瀏覽器同時送兩個、讀到舊的。
			context.Response.Cookies.Delete(CookieName(controller), new CookieOptions { Path = "/CNT" });
			context.Response.Cookies.Append(
				CookieName(controller),
				context.Request.QueryString.Value ?? string.Empty,
				new CookieOptions
				{
					HttpOnly = true,
					IsEssential = true,
					SameSite = SameSiteMode.Lax,
					Path = "/"
				});
		}

		/// <summary>
		/// 回列表的網址：帶回記住的查詢條件。
		/// 指定 rowId 時加上 #row-編號，列表會捲到那一筆並標示；
		/// firstPage 用在新增之後：回到預設排序（新到舊）的第一頁，新資料才會在畫面上。
		/// </summary>
		public static string Build(HttpContext context, IUrlHelper url, string controller, int? rowId = null, bool firstPage = false)
		{
			var listUrl = url.Action("Index", controller, new { area = "CNT" }) ?? "/";

			context.Request.Cookies.TryGetValue(CookieName(controller), out var saved);
			var query = QueryHelpers.ParseQuery(saved);
			if (firstPage)
			{
				query.Remove("page");
				query.Remove("sortField");
				query.Remove("sortOrder");
			}

			var fragment = rowId.HasValue ? $"#row-{rowId.Value}" : string.Empty;
			return listUrl + QueryString.Create(query).ToUriComponent() + fragment;
		}

		private static string CookieName(string controller) => CookiePrefix + controller.ToLowerInvariant();
	}
}
