using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.CNT.Rcl.Areas.CNT.Controllers
{
	/// <summary>營養素（食材的營養數值從這裡選）</summary>
	[Area("CNT")]
	public class NutritionAnalytesController : Controller
	{
		private readonly IAnalyteAdminService _analytes;

		public NutritionAnalytesController(IAnalyteAdminService analytes) => _analytes = analytes;

		[HttpGet]
		public async Task<IActionResult> Index(CancellationToken ct) => View(await _analytes.GetCategoryOptionsAsync(ct));

		[HttpGet]
		public async Task<IActionResult> List([FromQuery] DataTableRequest? request, AnalyteFilter filter, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows) = await _analytes.GetListAsync(filter, list, ct);
			return this.ListPage(list, total, filtered, rows);
		}

		[HttpGet]
		public async Task<IActionResult> Form(int? id, CancellationToken ct)
			=> await _analytes.GetFormAsync(id, ct) is { } form ? PartialView("_Form", form) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(AnalyteEditDto form, CancellationToken ct)
			=> ModelState.IsValid ? this.Saved(await _analytes.SaveAsync(form, ct)) : this.InvalidForm();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete(int[] ids, CancellationToken ct) => this.Saved(await _analytes.DeleteAsync(ids, ct));
	}
}
