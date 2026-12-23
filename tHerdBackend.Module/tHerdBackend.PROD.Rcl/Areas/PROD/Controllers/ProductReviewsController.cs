using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.PROD.Rcl.Areas.PROD.Controllers
{
	/// <summary>會員寫的商品評價</summary>
	[Area("PROD")]
	public class ProductReviewsController : Controller
	{
		private readonly IProductReviewAdminService _reviews;
		private readonly ICurrentUser _me;

		public ProductReviewsController(IProductReviewAdminService reviews, ICurrentUser me)
		{
			_reviews = reviews;
			_me = me;
		}

		[HttpGet]
		public IActionResult Index() => View();

		[HttpGet]
		public async Task<IActionResult> List([FromQuery] DataTableRequest? request, ReviewFilter filter, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows, counts) = await _reviews.GetListAsync(filter, list, ct);
			return this.ListPage(list, total, filtered, rows, counts);
		}

		[HttpGet]
		public async Task<IActionResult> Details(int id, CancellationToken ct)
			=> await _reviews.GetDetailsAsync(id, ct) is { } review ? PartialView("_Details", review) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> SetVisible(int[] ids, bool visible, CancellationToken ct)
			=> this.Saved(await _reviews.SetVisibleAsync(ids, visible, _me.UserNumberId, ct));
	}
}
