using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Interfaces.CS;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.CS.Rcl.Areas.CS.Controllers
{
	/// <summary>FAQ 分類，也是客服工單的問題分類</summary>
	[Area("CS")]
	public class FaqCategoriesController : Controller
	{
		private readonly IFaqCategoryAdminService _categories;

		public FaqCategoriesController(IFaqCategoryAdminService categories) => _categories = categories;

		[HttpGet]
		public IActionResult Index() => View();

		[HttpGet]
		public async Task<IActionResult> List([FromQuery] DataTableRequest? request, string? keyword, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows) = await _categories.GetListAsync(keyword, list, ct);
			return this.ListPage(list, total, filtered, rows);
		}

		/// <summary>新增（沒有 id）或修改的表單</summary>
		[HttpGet]
		public async Task<IActionResult> Form(int? id, CancellationToken ct)
			=> await _categories.GetFormAsync(id, ct) is { } form ? PartialView("_Form", form) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(FaqCategoryEditDto form, CancellationToken ct)
			=> ModelState.IsValid ? this.Saved(await _categories.SaveAsync(form, ct)) : this.InvalidForm();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> SetOrder(int id, [Range(0, 999_999, ErrorMessage = "請填 0 到 999,999 的整數")] int orderSeq, CancellationToken ct)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			await _categories.SetOrderAsync(id, orderSeq, ct);
			return this.Saved("排序已儲存");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> SetActive(int id, bool isActive, CancellationToken ct)
			=> this.Saved(await _categories.SetActiveAsync(id, isActive, ct));

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete(int[] ids, CancellationToken ct) => this.Saved(await _categories.DeleteAsync(ids, ct));
	}
}
