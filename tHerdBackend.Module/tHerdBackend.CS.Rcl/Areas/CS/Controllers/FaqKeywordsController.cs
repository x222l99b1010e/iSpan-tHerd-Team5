using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Interfaces.CS;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.CS.Rcl.Areas.CS.Controllers
{
	/// <summary>FAQ 的搜尋關鍵字。同一個關鍵字掛在好幾筆 FAQ 時當成一組處理，識別用的就是關鍵字本身</summary>
	[Area("CS")]
	public class FaqKeywordsController : Controller
	{
		private readonly IFaqAdminService _faqs;

		public FaqKeywordsController(IFaqAdminService faqs) => _faqs = faqs;

		[HttpGet]
		public IActionResult Index() => View();

		[HttpGet]
		public async Task<IActionResult> List([FromQuery] DataTableRequest? request, string? keyword, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows) = await _faqs.GetKeywordsAsync(keyword, list, ct);
			return this.ListPage(list, total, filtered, rows);
		}

		/// <summary>新增（沒有 id）或修改的表單</summary>
		[HttpGet]
		public async Task<IActionResult> Form(string? id, CancellationToken ct)
			=> await _faqs.GetKeywordFormAsync(id, ct) is { } form ? PartialView("_Form", form) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(FaqKeywordEditDto form, CancellationToken ct)
			=> ModelState.IsValid ? this.Saved(await _faqs.SaveKeywordAsync(form, ct)) : this.InvalidForm();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete(string[] ids, CancellationToken ct) => this.Saved(await _faqs.DeleteKeywordsAsync(ids, ct));
	}
}
