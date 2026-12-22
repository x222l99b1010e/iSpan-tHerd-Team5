using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.MKT.Rcl.Areas.MKT.Controllers
{
	public class AdsController : MktListController<AdRowDto>
	{
		private readonly IAdAdminService _ads;
		private readonly ICurrentUser _me;

		public AdsController(IAdAdminService ads, ICurrentUser me) : base(ads)
		{
			_ads = ads;
			_me = me;
		}

		/// <summary>新增（沒有 id）或修改的表單</summary>
		[HttpGet]
		public async Task<IActionResult> Form(int? id, CancellationToken ct)
			=> await _ads.GetFormAsync(id, ct) is { } form ? PartialView("_Form", form) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(AdEditDto form, CancellationToken ct)
			=> ModelState.IsValid ? this.Saved(await _ads.SaveAsync(form, _me.UserNumberId, ct)) : this.InvalidForm();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete(int id, CancellationToken ct)
		{
			await _ads.DeleteAsync(id, ct);
			return this.Saved("廣告已刪除");
		}
	}
}
