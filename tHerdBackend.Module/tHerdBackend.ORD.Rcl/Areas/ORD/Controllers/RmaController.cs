using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.ORD.Rcl.Areas.ORD.Controllers
{
	/// <summary>退換貨申請的審核與結案</summary>
	[Area("ORD")]
	public class RmaController : Controller
	{
		private readonly IReturnAdminService _returns;
		private readonly ICurrentUser _me;

		public RmaController(IReturnAdminService returns, ICurrentUser me)
		{
			_returns = returns;
			_me = me;
		}

		[HttpGet]
		public IActionResult Index() => View();

		[HttpGet]
		public async Task<IActionResult> List([FromQuery] DataTableRequest? request, [FromQuery] ReturnFilter filter, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows, counts) = await _returns.GetListAsync(filter, list, ct);
			return this.ListPage(list, total, filtered, rows, counts);
		}

		[HttpGet]
		public async Task<IActionResult> Details(int id, CancellationToken ct)
			=> await _returns.GetDetailsAsync(id, ct) is { } details ? PartialView("_Details", details) : NotFound();

		/// <summary>核准或駁回</summary>
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Review(ReturnReviewDto form, CancellationToken ct)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			var (message, errors) = await _returns.ReviewAsync(form, _me.UserNumberId, ct);
			foreach (var error in errors) ModelState.AddModelError(error.Field, error.Message);
			return ModelState.IsValid ? this.Saved(message) : this.InvalidForm();
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Complete(int returnRequestId, CancellationToken ct)
			=> this.Saved(await _returns.CompleteAsync(returnRequestId, _me.UserNumberId, ct));
	}
}
