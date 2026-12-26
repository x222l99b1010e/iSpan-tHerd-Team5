using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.CNT.Rcl.Areas.CNT.Controllers
{
	/// <summary>文章與商品共用的標籤</summary>
	[Area("CNT")]
	public class TagsController : Controller
	{
		private readonly ITagAdminService _tags;

		public TagsController(ITagAdminService tags) => _tags = tags;

		[HttpGet]
		public IActionResult Index() => View();

		[HttpGet]
		public async Task<IActionResult> List([FromQuery] DataTableRequest? request, TagFilter filter, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows, counts) = await _tags.GetListAsync(filter, list, ct);
			return this.ListPage(list, total, filtered, rows, counts);
		}

		[HttpGet]
		public async Task<IActionResult> Form(int? id, CancellationToken ct)
			=> await _tags.GetFormAsync(id, ct) is { } form ? PartialView("_Form", form) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(TagEditDto form, CancellationToken ct)
			=> ModelState.IsValid ? this.Saved(await _tags.SaveAsync(form, ct)) : this.InvalidForm();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> SetActive(int id, bool isActive, CancellationToken ct) => this.Saved(await _tags.SetActiveAsync(id, isActive, ct));

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete(int[] ids, CancellationToken ct) => this.Saved(await _tags.DeleteAsync(ids, ct));

		/// <summary>管理掛了這個標籤的商品</summary>
		[HttpGet]
		public async Task<IActionResult> Products(int id, string? returnUrl, [FromServices] IProductService products, CancellationToken ct)
		{
			if (await _tags.GetProductsPageAsync(id, ct) is not { } page) return NotFound();
			ViewData["ReturnUrl"] = Url.IsLocalUrl(returnUrl) ? returnUrl : Url.Action(nameof(Index));
			ViewData["Options"] = await products.GetOptionsAsync(ct);
			return View(page);
		}

		[HttpGet]
		public async Task<IActionResult> ProductList([FromQuery] DataTableRequest? request, TagProductFilter filter, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows, counts) = await _tags.GetProductsAsync(filter, list, ct);
			return this.ListPage(list, total, filtered, rows, counts);
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> AddProducts(int id, int[] productIds, CancellationToken ct) => this.Saved(await _tags.AddProductsAsync(id, productIds, ct));

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> RemoveProducts(int id, int[] productIds, CancellationToken ct) => this.Saved(await _tags.RemoveProductsAsync(id, productIds, ct));
	}
}
