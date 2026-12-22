using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.SUP.Supplier;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.SUP.Rcl.Areas.SUP.Controllers
{
	[Area("SUP")]
	public class SuppliersController : Controller
	{
		private readonly ISupplierService _suppliers;
		private readonly ICurrentUser _me;

		public SuppliersController(ISupplierService suppliers, ICurrentUser me)
		{
			_suppliers = suppliers;
			_me = me;
		}

		[HttpGet]
		public IActionResult Index() => View();

		/// <summary>清單資料（DataTables 伺服器分頁）</summary>
		[HttpGet]
		public async Task<IActionResult> List([FromQuery] DataTableRequest? request, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows) = await _suppliers.GetListAsync(list, ct);
			return this.ListPage(list, total, filtered, rows);
		}

		[HttpGet]
		public async Task<IActionResult> Details(int id, CancellationToken ct)
			=> await _suppliers.GetDetailsAsync(id, ct) is { } supplier ? PartialView("_Details", supplier) : NotFound();

		/// <summary>新增（沒有 id）或修改的表單</summary>
		[HttpGet]
		public async Task<IActionResult> Form(int? id, CancellationToken ct)
		{
			var form = id == null ? new SupplierEditDto() : await _suppliers.GetForEditAsync(id.Value, ct);
			return form == null ? NotFound() : PartialView("_Form", form);
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(SupplierEditDto form, CancellationToken ct)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			await _suppliers.SaveAsync(form, _me.UserNumberId, ct);
			return this.Saved($"供應商「{form.SupplierName.Trim()}」已儲存");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ToggleActive(int id, bool isActive, CancellationToken ct)
		{
			await _suppliers.SetActiveAsync(id, isActive, _me.UserNumberId, ct);
			return this.Saved(isActive ? "供應商已啟用" : "供應商已停用");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete(int id, CancellationToken ct)
		{
			await _suppliers.DeleteAsync(id, ct);
			return this.Saved("供應商已刪除");
		}
	}
}
