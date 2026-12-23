using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Interfaces.CS;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.CS.Rcl.Areas.CS.Controllers
{
	/// <summary>前台常見問題的內容</summary>
	[Area("CS")]
	public class FaqsController : Controller
	{
		private readonly IFaqAdminService _faqs;

		public FaqsController(IFaqAdminService faqs) => _faqs = faqs;

		[HttpGet]
		public async Task<IActionResult> Index(CancellationToken ct) => View(await _faqs.GetCategoriesAsync(ct));

		[HttpGet]
		public async Task<IActionResult> List([FromQuery] DataTableRequest? request, [FromQuery] FaqFilter filter, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows, counts) = await _faqs.GetListAsync(filter, list, ct);
			return this.ListPage(list, total, filtered, rows, counts);
		}

		/// <summary>新增（沒有 id）或修改的表單</summary>
		[HttpGet]
		public async Task<IActionResult> Form(int? id, CancellationToken ct)
			=> await _faqs.GetFormAsync(id, ct) is { } form ? PartialView("_Form", form) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(FaqEditDto form, CancellationToken ct)
			=> ModelState.IsValid ? this.Saved(await _faqs.SaveAsync(form, ct)) : this.InvalidForm();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> SetActive(int id, bool isActive, CancellationToken ct)
			=> this.Saved(await _faqs.SetActiveAsync(id, isActive, ct));

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete(int[] ids, CancellationToken ct) => this.Saved(await _faqs.DeleteAsync(ids, ct));
	}
}
