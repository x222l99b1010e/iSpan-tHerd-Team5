using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Services.USER;

namespace tHerdBackend.Admin.Infrastructure.Auth
{
	/// <summary>
	/// 模組權限：進某個模組（網址的 Area）的頁面或 API，帳號的角色必須在「角色與權限」勾選該模組。
	/// 超級管理員不受限；沒有 Area 的頁面（首頁、錯誤頁）與每個員工自己的「個人資料」不檢查。
	/// </summary>
	public sealed class ModuleAccessFilter : IAsyncAuthorizationFilter
	{
		private static readonly HashSet<string> Modules = new(StringComparer.OrdinalIgnoreCase)
			{ "CNT", "CS", "MKT", "ORD", "PROD", "SUP", "SYS", "USER" };

		// SYS 裡被各模組頁面共用的圖片上傳、檔案清單：有任一模組就能用。沒列在這裡的（圖片管理的搬移、批次刪除等）
		// 都要有 SYS 模組；新增端點預設也是要 SYS 模組，真的要共用才加進來
		private static readonly HashSet<string> SharedSysActions = new(StringComparer.OrdinalIgnoreCase)
		{
			"Images/RenderFileListPartial", "Images/GetFileDetail", "Images/UpdateFile", "Images/DeleteFile",
			"UploadTest/SaveFiles", "UploadTest/GetFilesByProg"
		};

		private readonly ModuleAccessService _access;

		public ModuleAccessFilter(ModuleAccessService access) => _access = access;

		public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
		{
			var http = context.HttpContext;
			if (http.User.Identity?.IsAuthenticated != true) return; // 未登入由全站的登入檢查處理
			if (context.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any()) return;

			var values = context.RouteData.Values;
			var area = values["area"] as string;
			if (string.IsNullOrEmpty(area) || !Modules.Contains(area)) return;

			var roles = http.User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
			if (roles.Contains(RoleNames.SuperAdmin)) return;

			var controller = values["controller"] as string ?? string.Empty;
			var action = values["action"] as string ?? string.Empty;

			// 員工自己的個人資料：每個員工都能進
			if (area.Equals("USER", StringComparison.OrdinalIgnoreCase) && controller.Equals("Me", StringComparison.OrdinalIgnoreCase))
				return;

			var modules = await _access.GetModulesAsync(roles);

			var allowed = area.Equals("SYS", StringComparison.OrdinalIgnoreCase)
				&& SharedSysActions.Contains($"{controller}/{action}")
				? modules.Count > 0
				: modules.Contains(area);
			if (allowed) return;

			var isPageRequest = HttpMethods.IsGet(http.Request.Method) && IsNavigation(http.Request);

			// 網站根網址原本落在 CS 儀表板：沒有客服權限的員工改導到自己有權限的第一個頁面
			if (isPageRequest && http.Request.Path == "/" && modules.Count > 0)
			{
				var landing = await _access.GetLandingUrlAsync(modules);
				if (landing != null)
				{
					context.Result = new LocalRedirectResult(landing);
					return;
				}
			}

			if (isPageRequest)
			{
				context.Result = new ForbidResult(); // 導到「沒有權限」頁
				return;
			}

			context.Result = new JsonResult(new { ok = false, message = "沒有這個模組的權限，請聯絡超級管理員" })
			{
				StatusCode = StatusCodes.Status403Forbidden
			};
		}

		// 瀏覽器開頁面：Sec-Fetch-Mode 是 navigate；沒帶這個標頭的舊瀏覽器就看是不是要 HTML
		private static bool IsNavigation(HttpRequest request)
		{
			var mode = request.Headers["Sec-Fetch-Mode"].ToString();
			if (!string.IsNullOrEmpty(mode)) return mode.Equals("navigate", StringComparison.OrdinalIgnoreCase);
			return request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase)
				&& !request.Headers.ContainsKey("X-Requested-With");
		}
	}
}
