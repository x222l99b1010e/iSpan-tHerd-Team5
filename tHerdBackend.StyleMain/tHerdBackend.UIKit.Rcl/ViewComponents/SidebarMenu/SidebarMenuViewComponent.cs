using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Services.USER;

namespace tHerdBackend.UIKit.Rcl.ViewComponents.SidebarMenu
{
	/// <summary>
	/// 側欄選單：只列出這個帳號真的打得開的頁面。
	/// 模組用和權限檢查同一套判斷，控制器限定角色的頁面（例如員工管理）也一併過濾
	/// </summary>
	public class SidebarMenuViewComponent : ViewComponent
	{
		private readonly ISysProgramConfigRepository _menu;
		private readonly ModuleAccessService _access;
		private readonly IActionDescriptorCollectionProvider _actions;

		public SidebarMenuViewComponent(
			ISysProgramConfigRepository menu,
			ModuleAccessService access,
			IActionDescriptorCollectionProvider actions)
		{
			_menu = menu;
			_access = access;
			_actions = actions;
		}

		public async Task<IViewComponentResult> InvokeAsync()
		{
			SetCurrentRoute();

			var roles = HttpContext.User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
			var isSuperAdmin = roles.Contains(RoleNames.SuperAdmin);
			var allowed = isSuperAdmin ? null : await _access.GetModulesAsync(roles);

			var menu = (await _menu.GetSidebarAsync())
				.Where(m => allowed == null || allowed.Contains(m.ModuleId))
				.Select(m => new MenuModuleDto
				{
					ModuleId = m.ModuleId,
					ModuleName = m.ModuleName,
					Icon = m.Icon,
					Items = m.Items.Where(item => CanOpen(item, roles)).ToList()
				})
				.Where(m => m.Items.Count > 0);

			return View("Default", menu);
		}

		private bool CanOpen(MenuItemDto item, List<string> roles)
		{
			var controller = _actions.ActionDescriptors.Items
				.OfType<ControllerActionDescriptor>()
				.FirstOrDefault(a => string.Equals(a.ControllerName, item.Controller, StringComparison.OrdinalIgnoreCase)
					&& a.RouteValues.TryGetValue("area", out var area) && string.Equals(area, item.Area, StringComparison.OrdinalIgnoreCase));
			var required = controller?.ControllerTypeInfo.GetCustomAttributes<AuthorizeAttribute>()
				.Select(a => a.Roles)
				.Where(r => !string.IsNullOrEmpty(r)) ?? Enumerable.Empty<string?>();
			return required.All(r => r!.Split(',', StringSplitOptions.TrimEntries).Any(roles.Contains));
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
