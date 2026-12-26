using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.USER.Rcl.Areas.USER.Controllers
{
	/// <summary>
	/// 角色與模組權限：只開放超級管理員
	/// </summary>
	[Area("USER")]
	[Authorize(Roles = RoleNames.SuperAdmin)]
	public class UserPermissionsController : Controller
	{
		private readonly IRoleAdminService _roles;

		public UserPermissionsController(IRoleAdminService roles) => _roles = roles;

		[HttpGet]
		public IActionResult Index() => View();

		/// <summary>清單資料（DataTables 伺服器分頁）</summary>
		[HttpGet]
		public async Task<IActionResult> List([FromQuery] DataTableRequest? request, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows) = await _roles.GetListAsync(list, ct);
			return this.ListPage(list, total, filtered, rows);
		}

		[HttpGet]
		public async Task<IActionResult> Form(string? id, CancellationToken ct)
			=> await _roles.GetFormAsync(id, ct) is { } form ? PartialView("_Form", form) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(RoleEditDto form)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			if (string.IsNullOrEmpty(form.Id))
			{
				await _roles.CreateAsync(form);
				return this.Saved("角色已建立，請按「設定模組」勾選可以使用的模組");
			}
			await _roles.UpdateDescriptionAsync(form);
			return this.Saved("描述已儲存");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete(string id, CancellationToken ct)
		{
			await _roles.DeleteAsync(id, ct);
			return this.Saved("角色已刪除");
		}

		[HttpGet]
		public async Task<IActionResult> Modules(string id, CancellationToken ct)
			=> await _roles.GetModulesAsync(id, ct) is { } form ? PartialView("_Modules", form) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> SaveModules(RoleModulesDto form, CancellationToken ct)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			await _roles.SaveModulesAsync(form, ct);
			return this.Saved("模組權限已儲存，已登入的員工約 30 秒內生效");
		}
	}
}
