using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.MKT.Rcl.Areas.MKT.Controllers
{
	public class CouponsController : MktListController<CouponRowDto>
	{
		private readonly ICouponAdminService _coupons;
		private readonly ICurrentUser _me;

		public CouponsController(ICouponAdminService coupons, ICurrentUser me) : base(coupons)
		{
			_coupons = coupons;
			_me = me;
		}

		/// <summary>新增（沒有 id）或修改的表單</summary>
		[HttpGet]
		public async Task<IActionResult> Form(int? id, CancellationToken ct)
			=> await _coupons.GetFormAsync(id, ct) is { } form ? PartialView("_Form", form) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(CouponEditDto form, CancellationToken ct)
			=> ModelState.IsValid ? this.Saved(await _coupons.SaveAsync(form, _me.UserNumberId, ct)) : this.InvalidForm();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete(int id, CancellationToken ct)
		{
			await _coupons.DeleteAsync(id, ct);
			return this.Saved("優惠券已刪除");
		}

		#region 使用門檻

		[HttpGet]
		public async Task<IActionResult> Rules(CancellationToken ct) => PartialView("_Rules", await _coupons.GetRulesAsync(ct));

		[HttpGet]
		public async Task<IActionResult> RuleForm(int? id, CancellationToken ct)
			=> await _coupons.GetRuleFormAsync(id, ct) is { } form ? PartialView("_RuleForm", form) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> SaveRule(CouponRuleEditDto form, CancellationToken ct)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			await _coupons.SaveRuleAsync(form, _me.UserNumberId, ct);
			return this.Saved("使用門檻已儲存");
		}

		#endregion
	}
}
