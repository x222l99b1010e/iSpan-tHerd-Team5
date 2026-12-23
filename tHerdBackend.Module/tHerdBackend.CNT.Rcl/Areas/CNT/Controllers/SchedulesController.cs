using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.CNT.Rcl.Areas.CNT.Controllers
{
	/// <summary>文章的發布、下架排程</summary>
	[Area("CNT")]
	public class SchedulesController : Controller
	{
		private readonly IArticleScheduleAdminService _schedules;

		public SchedulesController(IArticleScheduleAdminService schedules) => _schedules = schedules;

		[HttpGet]
		public IActionResult Index() => View();

		[HttpGet]
		public async Task<IActionResult> List([FromQuery] DataTableRequest? request, ScheduleFilter filter, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows, counts) = await _schedules.GetListAsync(filter, list, ct);
			return this.ListPage(list, total, filtered, rows, counts);
		}

		/// <summary>文章編輯頁上，這篇文章自己的排程</summary>
		[HttpGet]
		public async Task<IActionResult> ByArticle(int pageId, CancellationToken ct) => PartialView("_ByArticle", await _schedules.GetByArticleAsync(pageId, ct));

		[HttpGet]
		public async Task<IActionResult> Form(int? id, int? pageId, CancellationToken ct)
			=> await _schedules.GetFormAsync(id, pageId, ct) is { } form ? PartialView("_Form", form) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(ScheduleEditDto form, CancellationToken ct)
			=> ModelState.IsValid ? this.Saved(await _schedules.SaveAsync(form, ct)) : this.InvalidForm();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete(int id, CancellationToken ct) => this.Saved(await _schedules.DeleteAsync(id, ct));
	}
}
