using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.CNT.Rcl.Areas.CNT.Controllers
{
	/// <summary>文章編輯頁的內容區塊</summary>
	[Area("CNT")]
	public class PageBlocksController : Controller
	{
		private readonly IArticleBlockAdminService _blocks;

		public PageBlocksController(IArticleBlockAdminService blocks) => _blocks = blocks;

		[HttpGet]
		public async Task<IActionResult> List(int pageId, CancellationToken ct) => PartialView("_List", await _blocks.GetListAsync(pageId, ct));

		/// <summary>修改給 id；新增給 pageId 與 type</summary>
		[HttpGet]
		public async Task<IActionResult> Form(int id, int pageId, string? type, CancellationToken ct)
			=> await _blocks.GetFormAsync(id, pageId, type, ct) is { } form ? PartialView("_Form", form) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(ArticleBlockEditDto form, CancellationToken ct)
			=> ModelState.IsValid ? this.Saved(await _blocks.SaveAsync(form, ct)) : this.InvalidForm();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete(int id, CancellationToken ct) => this.Saved(await _blocks.DeleteAsync(id, ct));

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Reorder(int pageId, int[] ids, CancellationToken ct)
		{
			await _blocks.ReorderAsync(pageId, ids, ct);
			return this.Saved("順序已儲存");
		}
	}
}
