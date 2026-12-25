using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.CNT.Rcl.Areas.CNT.Controllers
{
	/// <summary>食材與它的營養數值</summary>
	[Area("CNT")]
	public class NutritionsController : Controller
	{
		private const string BadNumber = "有欄位填錯了：含量與標準差只能填 0 以上的數字，樣本數要是整數";

		private readonly IFoodAdminService _foods;

		public NutritionsController(IFoodAdminService foods) => _foods = foods;

		[HttpGet]
		public async Task<IActionResult> Index(CancellationToken ct)
		{
			ViewData["DataTypes"] = await _foods.GetDataTypesAsync(ct);
			return View(await _foods.GetCategoriesAsync(ct));
		}

		[HttpGet]
		public async Task<IActionResult> List([FromQuery] DataTableRequest? request, FoodFilter filter, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows) = await _foods.GetListAsync(filter, list, ct);
			return this.ListPage(list, total, filtered, rows);
		}

		[HttpGet]
		public async Task<IActionResult> Details(int id, CancellationToken ct)
			=> await _foods.GetDetailsAsync(id, ct) is { } food ? PartialView("_Details", food) : NotFound();

		/// <summary>新增視窗</summary>
		[HttpGet]
		public async Task<IActionResult> Create(CancellationToken ct) => PartialView("_Create", await _foods.GetFormAsync(null, ct));

		[HttpGet]
		public async Task<IActionResult> Edit(int id, string? returnUrl, CancellationToken ct)
		{
			if (await _foods.GetFormAsync(id, ct) is not { } form) return NotFound();
			ViewData["ReturnUrl"] = Url.IsLocalUrl(returnUrl) ? returnUrl : Url.Action(nameof(Index));
			return View(form);
		}

		/// <summary>新增或修改基本資料。新增後前端接著開編輯頁填營養數值</summary>
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(FoodEditDto form, CancellationToken ct)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			var (id, version, errors) = await _foods.SaveAsync(form, ct);
			return errors.Count > 0 ? this.Saved(("", errors)) : Json(new { success = true, message = "基本資料已儲存", version, url = Url.Action(nameof(Edit), new { id }) });
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete(int id, CancellationToken ct) => this.Saved(await _foods.DeleteAsync(id, ct));

		/// <summary>編輯頁的營養數值表</summary>
		[HttpGet]
		public async Task<IActionResult> Values(int id, CancellationToken ct)
			=> await _foods.GetValuesAsync(id, ct) is { } values ? PartialView("_Values", values) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> SaveValues(int id, List<FoodValueEditDto> values, bool confirmed, CancellationToken ct)
		{
			if (!ModelState.IsValid) return BadRequest(new { success = false, message = BadNumber });
			var (changed, warnings) = await _foods.SaveValuesAsync(id, values, confirmed, ct);
			return SavedOrWarned($"已儲存 {changed} 筆", warnings);
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> AddValue(int id, FoodValueEditDto value, bool confirmed, CancellationToken ct)
		{
			if (!ModelState.IsValid) return BadRequest(new { success = false, message = BadNumber });
			return SavedOrWarned("已加入", await _foods.AddValueAsync(id, value, confirmed, ct));
		}

		/// <summary>有提醒時還沒有存檔，前端問過管理者後帶 confirmed 再送一次</summary>
		private JsonResult SavedOrWarned(string message, List<string> warnings)
			=> warnings.Count > 0 ? Json(new { success = true, warning = string.Join('\n', warnings) }) : this.Saved(message);

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> DeleteValue(int id, long measurementId, CancellationToken ct)
		{
			await _foods.DeleteValueAsync(id, measurementId, ct);
			return this.Saved("已刪除");
		}
	}
}
