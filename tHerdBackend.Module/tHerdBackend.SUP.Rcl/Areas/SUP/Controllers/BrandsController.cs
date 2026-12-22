using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.SUP.Brand;
using tHerdBackend.Core.DTOs.SUP.BrandLayout;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.SUP.Rcl.Areas.SUP.Controllers
{
	[Area("SUP")]
	public class BrandsController : Controller
	{
		private readonly IBrandAdminService _brands;
		private readonly IBrandLayoutService _layouts;
		private readonly ISupplierService _suppliers;
		private readonly ICurrentUser _me;

		public BrandsController(IBrandAdminService brands, IBrandLayoutService layouts, ISupplierService suppliers, ICurrentUser me)
		{
			_brands = brands;
			_layouts = layouts;
			_suppliers = suppliers;
			_me = me;
		}

		#region 品牌

		[HttpGet]
		public async Task<IActionResult> Index(CancellationToken ct) => View(await _suppliers.GetOptionsAsync(ct));

		/// <summary>清單資料（DataTables 伺服器分頁）</summary>
		[HttpGet]
		public async Task<IActionResult> List([FromQuery] BrandFilter filter, [FromQuery] DataTableRequest? request, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows) = await _brands.GetListAsync(filter, list, ct);
			return this.ListPage(list, total, filtered, rows);
		}

		[HttpGet]
		public async Task<IActionResult> Details(int id, CancellationToken ct)
			=> await _brands.GetDetailsAsync(id, ct) is { } brand ? PartialView("_Details", brand) : NotFound();

		/// <summary>新增（沒有 id）或修改的表單</summary>
		[HttpGet]
		public async Task<IActionResult> Form(int? id, int? supplierId, CancellationToken ct)
		{
			var form = id == null ? new BrandEditDto { SupplierId = supplierId } : await _brands.GetForEditAsync(id.Value, ct);
			if (form == null) return NotFound();
			ViewData["Suppliers"] = await _suppliers.GetOptionsAsync(ct);
			return PartialView("_Form", form);
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(BrandEditDto form, CancellationToken ct)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			await _brands.SaveAsync(form, _me.UserNumberId, ct);
			return this.Saved($"品牌「{form.BrandName.Trim()}」已儲存");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ToggleActive(int id, bool isActive, CancellationToken ct)
		{
			await _brands.SetActiveAsync(id, isActive, _me.UserNumberId, ct);
			return this.Saved(isActive ? "品牌已啟用" : "品牌已停用");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ToggleFeatured(int id, bool isActive, CancellationToken ct)
		{
			await _brands.SetFeaturedAsync(id, isActive, _me.UserNumberId, ct);
			return this.Saved(isActive ? "已設為精選品牌" : "已取消精選");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete(int id, CancellationToken ct)
		{
			await _brands.DeleteAsync(id, ct);
			return this.Saved("品牌已刪除");
		}

		#endregion

		#region 折扣

		[HttpGet]
		public async Task<IActionResult> Discount(int id, CancellationToken ct)
		{
			if (await _brands.GetDiscountAsync(id, ct) is not { } discount) return NotFound();
			ViewData["Discount"] = discount;
			return PartialView("_Discount", discount.Form);
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Discount(BrandDiscountEditDto form, CancellationToken ct)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			await _brands.SaveDiscountAsync(form, _me.UserNumberId, ct);
			return this.Saved("折扣已儲存");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> EndDiscount(int id, CancellationToken ct)
			=> this.Saved(await _brands.EndDiscountAsync(id, _me.UserNumberId, ct));

		#endregion

		#region 版面

		/// <summary>一個品牌的版面版本</summary>
		[HttpGet]
		public async Task<IActionResult> Layouts(int id, string? returnUrl, CancellationToken ct)
		{
			if (await _layouts.GetListAsync(id, ct) is not { } list) return NotFound();
			ViewData["ReturnUrl"] = ListUrl(returnUrl);
			return View(list);
		}

		/// <summary>修改既有版本，或（沒有 layoutId）用指定的來源準備一個新版本</summary>
		[HttpGet]
		public async Task<IActionResult> LayoutEdit(int id, int? layoutId, BrandLayoutSource source, int? copyFrom, string? returnUrl, CancellationToken ct)
		{
			var form = layoutId == null
				? await _layouts.PrepareNewAsync(id, source, copyFrom, ct)
				: await _layouts.GetForEditAsync(id, layoutId.Value, ct);
			if (form == null) return NotFound();
			ViewData["ReturnUrl"] = ListUrl(returnUrl);
			return View(form);
		}

		// 品牌清單的網址（帶著原本的查詢條件）
		private string ListUrl(string? returnUrl) => Url.IsLocalUrl(returnUrl) ? returnUrl! : Url.Action(nameof(Index))!;

		/// <summary>存檔；activate 為 true 時存好接著啟用。成功訊息在回到版本清單後顯示</summary>
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> SaveLayout(BrandLayoutEditDto form, bool activate, CancellationToken ct)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			var (layoutId, errors) = await _layouts.SaveAsync(form, _me.UserNumberId, ct);
			foreach (var error in errors) ModelState.AddModelError(error.Field, error.Message);
			if (!ModelState.IsValid) return this.InvalidForm();

			if (activate) await _layouts.ActivateAsync(form.BrandId, layoutId, _me.UserNumberId, ct);
			var message = $"版本「{form.LayoutVersion.Trim()}」已儲存{(activate ? "並啟用" : "")}";
			TempData["SuccessMessage"] = message;
			return this.Saved(message);
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ActivateLayout(int id, int layoutId, CancellationToken ct)
		{
			await _layouts.ActivateAsync(id, layoutId, _me.UserNumberId, ct);
			return this.Saved("已啟用，前台現在顯示這個版本");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> DeactivateLayout(int id, int layoutId, CancellationToken ct)
		{
			await _layouts.DeactivateAsync(id, layoutId, _me.UserNumberId, ct);
			return this.Saved("版本已停用");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> DeleteLayout(int id, int layoutId, CancellationToken ct)
		{
			await _layouts.DeleteAsync(id, layoutId, ct);
			return this.Saved("版本已刪除");
		}

		#endregion
	}
}
