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
	/// 員工管理：可改角色與密碼，只開放超級管理員
	/// </summary>
	[Area("USER")]
	[Authorize(Roles = RoleNames.SuperAdmin)]
	public class AdminsController : Controller
	{
		private readonly IStaffAdminService _staff;

		public AdminsController(IStaffAdminService staff) => _staff = staff;

		[HttpGet]
		public async Task<IActionResult> Index(CancellationToken ct) => View(await _staff.GetRolesAsync(ct));

		/// <summary>清單資料（DataTables 伺服器分頁）</summary>
		[HttpGet]
		public async Task<IActionResult> List([FromQuery] DataTableRequest? request, [FromQuery] StaffFilterDto filter, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows) = await _staff.GetListAsync(filter, list, ct);
			return this.ListPage(list, total, filtered, rows);
		}

		/// <summary>新增（沒有 id）或修改的表單</summary>
		[HttpGet]
		public async Task<IActionResult> Form(string? id, CancellationToken ct)
			=> await _staff.GetFormAsync(id, ct) is { } form ? PartialView("_Form", form) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(StaffEditDto form, CancellationToken ct)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			if (string.IsNullOrEmpty(form.Id)) return this.SavedWithPassword("員工已建立", await _staff.CreateAsync(form, ct));
			await _staff.UpdateAsync(form, ct);
			return this.Saved("員工資料已儲存");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> UpdateField(string id, string field, string? value, CancellationToken ct)
		{
			await _staff.UpdateFieldAsync(id, field, value, ct);
			return this.Saved("已儲存");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> SetActive(string id, bool isActive, CancellationToken ct)
		{
			await _staff.SetActiveAsync(id, isActive, ct);
			return this.Saved(isActive ? "員工已啟用" : "員工已停用");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ChangeRole(string id, string roleId, CancellationToken ct)
		{
			await _staff.ChangeRoleAsync(id, roleId, ct);
			return this.Saved("角色已更換，對方需要重新登入");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ChangePassword(StaffPasswordDto form, CancellationToken ct)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			await _staff.ChangePasswordAsync(form.Id, form.NewPassword!, ct);
			return this.Saved("密碼已更新，請用新密碼重新登入。幫別人改的，對方登入後要先換成自己的密碼");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ResetTwoFactor(string id, CancellationToken ct)
		{
			await _staff.ResetTwoFactorAsync(id, ct);
			return this.Saved("雙因素驗證已關閉，請員工登入後重新設定");
		}
	}
}
