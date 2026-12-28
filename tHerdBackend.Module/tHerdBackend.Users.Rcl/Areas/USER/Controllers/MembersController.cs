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
	/// 會員管理：只能操作「只有 Member 角色」的帳號。有 USER 模組的員工都能用（模組權限由全站篩選器檢查）
	/// </summary>
	[Area("USER")]
	public class MembersController : Controller
	{
		private readonly IMemberAdminService _members;

		public MembersController(IMemberAdminService members) => _members = members;

		[HttpGet]
		public IActionResult Index() => View();

		/// <summary>清單資料（DataTables 伺服器分頁）</summary>
		[HttpGet]
		public async Task<IActionResult> List([FromQuery] DataTableRequest? request, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows) = await _members.GetListAsync(list, ct);
			return this.ListPage(list, total, filtered, rows);
		}

		/// <summary>新增（沒有 id）或修改的表單</summary>
		[HttpGet]
		public async Task<IActionResult> Form(string? id, CancellationToken ct)
			=> await _members.GetFormAsync(id, ct) is { } form ? PartialView("_Form", form) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(MemberEditDto form, CancellationToken ct)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			if (string.IsNullOrEmpty(form.Id)) return this.SavedWithPassword("會員已建立", await _members.CreateAsync(form, ct));
			await _members.UpdateAsync(form, ct);
			return this.Saved("會員資料已儲存");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> UpdateField(string id, string field, string? value, CancellationToken ct)
		{
			await _members.UpdateFieldAsync(id, field, value, ct);
			return this.Saved("已儲存");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> SetActive(string id, bool isActive, CancellationToken ct)
		{
			await _members.SetActiveAsync(id, isActive, ct);
			return this.Saved(isActive ? "會員已啟用" : "會員已停用");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ResetPassword(string id, CancellationToken ct)
			=> this.SavedWithPassword("密碼已重設", await _members.ResetPasswordAsync(id, ct));

		/// <summary>有會員模組的員工都能重設密碼，再加上這一個就能登入會員的帳號，所以只有超級管理員能用</summary>
		[HttpPost]
		[ValidateAntiForgeryToken]
		[Authorize(Roles = RoleNames.SuperAdmin)]
		public async Task<IActionResult> CloseTwoFactor(string id, string? twoFactorReason, CancellationToken ct)
		{
			await _members.CloseTwoFactorAsync(id, twoFactorReason, ct);
			return this.Saved("兩步驟驗證已關閉，請會員登入後重新設定");
		}
	}
}
