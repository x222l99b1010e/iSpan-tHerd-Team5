using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Services.USER;

namespace tHerdBackend.UIKit.Rcl.Infrastructure
{
	/// <summary>
	/// 這個帳號真的打得開的選單頁面，側欄和登入後要去的第一頁共用。
	/// 模組用和權限檢查同一套判斷，控制器限定角色的頁面（例如員工管理）也一併過濾
	/// </summary>
	public class StaffMenu
	{
		private readonly ISysProgramConfigRepository _menu;
		private readonly ModuleAccessService _access;
		private readonly IActionDescriptorCollectionProvider _actions;

		public StaffMenu(ISysProgramConfigRepository menu, ModuleAccessService access, IActionDescriptorCollectionProvider actions)
		{
			_menu = menu;
			_access = access;
			_actions = actions;
		}

		public async Task<List<MenuModuleDto>> GetAsync(ClaimsPrincipal user)
		{
			var roles = user.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
			var allowed = await _access.GetModulesAsync(user);

			return (await _menu.GetSidebarAsync())
				.Where(m => allowed == null || allowed.Contains(m.ModuleId))
				.Select(m => new MenuModuleDto
				{
					ModuleId = m.ModuleId,
					ModuleName = m.ModuleName,
					Icon = m.Icon,
					Items = m.Items.Where(item => CanOpen(item, roles)).ToList()
				})
				.Where(m => m.Items.Count > 0)
				.ToList();
		}

		/// <summary>選單上第一個打得開的頁面；都打不開就回 null</summary>
		public async Task<string?> GetFirstUrlAsync(ClaimsPrincipal user)
		{
			var first = (await GetAsync(user))
				.SelectMany(m => m.Items.OrderBy(i => i.OrderSeq))
				.FirstOrDefault(i => !string.IsNullOrWhiteSpace(i.Area) && !string.IsNullOrWhiteSpace(i.Controller));
			return first == null ? null : $"/{first.Area}/{first.Controller}/{(string.IsNullOrWhiteSpace(first.ActionName) ? "Index" : first.ActionName)}";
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
	}
}
