using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.CNT.Rcl.Areas.CNT.Controllers
{
	/// <summary>文章清單（含回收桶）與編輯頁。內容區塊在 PageBlocks，排程在 Schedules</summary>
	[Area("CNT")]
	public class PagesController : Controller
	{
		private readonly IArticleAdminService _articles;

		public PagesController(IArticleAdminService articles) => _articles = articles;

		[HttpGet]
		public async Task<IActionResult> Index(CancellationToken ct)
		{
			ViewData["Tags"] = await _articles.GetTagsAsync(ct);
			return View(await _articles.GetTypesAsync(ct));
		}

		[HttpGet]
		public async Task<IActionResult> List([FromQuery] DataTableRequest? request, ArticleFilter filter, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows, counts) = await _articles.GetListAsync(filter, list, ct);
			return this.ListPage(list, total, filtered, rows, counts);
		}

		[HttpGet]
		public async Task<IActionResult> Preview(int id, CancellationToken ct)
			=> await _articles.GetPreviewAsync(id, ct) is { } article ? PartialView("_Preview", article) : NotFound();

		/// <summary>新增視窗</summary>
		[HttpGet]
		public async Task<IActionResult> Create(CancellationToken ct) => PartialView("_Create", await _articles.GetFormAsync(null, ct));

		/// <summary>建立草稿，前端接著開編輯頁加內容</summary>
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Create(ArticleEditDto form, CancellationToken ct)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			var (pageId, errors) = await _articles.CreateAsync(form, ct);
			return errors.Count > 0 ? this.Saved(("", errors)) : Json(new { success = true, url = Url.Action(nameof(Edit), new { id = pageId }) });
		}

		[HttpGet]
		public async Task<IActionResult> Edit(int id, string? returnUrl, CancellationToken ct)
		{
			if (await _articles.GetFormAsync(id, ct) is not { } form) return NotFound();
			ViewData["ReturnUrl"] = Url.IsLocalUrl(returnUrl) ? returnUrl : Url.Action(nameof(Index));
			return View(form);
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Edit(ArticleEditDto form, CancellationToken ct)
			=> ModelState.IsValid ? this.SavedForNextPage(await _articles.SaveAsync(form, ct)) : this.InvalidForm();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Trash(int id, CancellationToken ct) => this.Saved(await _articles.TrashAsync(id, ct));

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Restore(int id, CancellationToken ct) => this.Saved(await _articles.RestoreAsync(id, ct));

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Destroy(int id, CancellationToken ct) => this.Saved(await _articles.DestroyAsync(id, ct));
	}
}
