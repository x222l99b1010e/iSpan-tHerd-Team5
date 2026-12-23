using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.MKT.Rcl.Areas.MKT.Controllers
{
	public class CampaignsController : MktListController<CampaignRowDto>
	{
		private readonly ICampaignAdminService _campaigns;
		private readonly ICurrentUser _me;

		public CampaignsController(ICampaignAdminService campaigns, ICurrentUser me) : base(campaigns)
		{
			_campaigns = campaigns;
			_me = me;
		}

		/// <summary>新增（沒有 id）或修改的表單</summary>
		[HttpGet]
		public async Task<IActionResult> Form(int? id, CancellationToken ct)
			=> await _campaigns.GetFormAsync(id, ct) is { } form ? PartialView("_Form", form) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(CampaignEditDto form, CancellationToken ct)
			=> ModelState.IsValid ? this.Saved(await _campaigns.SaveAsync(form, _me.UserNumberId, ct)) : this.InvalidForm();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete(int id, CancellationToken ct)
		{
			await _campaigns.DeleteAsync(id, ct);
			return this.Saved("活動已刪除");
		}
	}
}
