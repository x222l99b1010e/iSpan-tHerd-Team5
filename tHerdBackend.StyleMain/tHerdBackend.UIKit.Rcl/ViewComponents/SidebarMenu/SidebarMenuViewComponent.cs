using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.UIKit.Rcl.ViewComponents.SidebarMenu
{
	/// <summary>側欄選單：只列出這個帳號真的打得開的頁面</summary>
	public class SidebarMenuViewComponent : ViewComponent
	{
		private readonly StaffMenu _menu;

		public SidebarMenuViewComponent(StaffMenu menu) => _menu = menu;

		public async Task<IViewComponentResult> InvokeAsync()
		{
			SetCurrentRoute();
			return View("Default", await _menu.GetAsync(HttpContext.User));
		}

		// 目前路由給 View 判斷哪個模組展開、哪一項標示；不在選單上的頁面用 ViewData["MenuController"] 指定屬於哪一項
		private void SetCurrentRoute()
		{
			string Value(string key) => RouteData.Values[key]?.ToString()
				?? HttpContext.GetRouteValue(key)?.ToString() ?? string.Empty;
			ViewData["CurrentArea"] = Value("area");
			ViewData["CurrentController"] = ViewData["MenuController"] ?? Value("controller");
			ViewData["CurrentAction"] = Value("action");
		}
	}
}
