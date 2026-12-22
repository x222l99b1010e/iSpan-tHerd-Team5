using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.SUP.Logistics;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.SUP.Rcl.Areas.SUP.Controllers
{
	[Area("SUP")]
	public class LogisticsController : Controller
	{
		private readonly ILogisticsAdminService _logistics;
		private readonly ICurrentUser _me;

		public LogisticsController(ILogisticsAdminService logistics, ICurrentUser me)
		{
			_logistics = logistics;
			_me = me;
		}

		[HttpGet]
		public IActionResult Index() => View();

		/// <summary>清單資料（DataTables 伺服器分頁）</summary>
		[HttpGet]
		public async Task<IActionResult> List([FromQuery] DataTableRequest? request, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows) = await _logistics.GetListAsync(list, ct);
			return this.ListPage(list, total, filtered, rows);
		}

		[HttpGet]
		public async Task<IActionResult> Details(int id, CancellationToken ct)
			=> await _logistics.GetDetailsAsync(id, ct) is { } logistics ? PartialView("_Details", logistics) : NotFound();

		/// <summary>新增（沒有 id）或修改的表單</summary>
		[HttpGet]
		public async Task<IActionResult> Form(int? id, CancellationToken ct)
		{
			var form = id == null ? new LogisticsEditDto() : await _logistics.GetForEditAsync(id.Value, ct);
			return form == null ? NotFound() : PartialView("_Form", form);
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(LogisticsEditDto form, CancellationToken ct)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			await _logistics.SaveAsync(form, _me.UserNumberId, ct);
			return this.Saved(form.LogisticsId == 0
				? $"物流商「{form.LogisticsName.Trim()}」已新增，目前是停用。設定好運費區間後再啟用"
				: $"物流商「{form.LogisticsName.Trim()}」已儲存");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ToggleActive(int id, bool isActive, CancellationToken ct)
		{
			await _logistics.SetActiveAsync(id, isActive, _me.UserNumberId, ct);
			return this.Saved(isActive ? "物流商已啟用" : "物流商已停用");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete(int id, CancellationToken ct)
		{
			await _logistics.DeleteAsync(id, ct);
			return this.Saved("物流商已刪除");
		}

		/// <summary>清單展開後的運費區間</summary>
		[HttpGet]
		public async Task<IActionResult> Rates(int id, CancellationToken ct)
			=> PartialView("_Rates", await _logistics.GetRatesAsync(id, ct));

		[HttpGet]
		public async Task<IActionResult> RateForm(int id, CancellationToken ct)
			=> PartialView("_RateForm", await _logistics.NewRateAsync(id, ct));

		/// <summary>存檔前先告訴使用者，現有的區間會跟著怎麼變</summary>
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> PreviewRate(LogisticsRateEditDto form, CancellationToken ct)
			=> ModelState.IsValid ? Json(new { success = true, changes = await _logistics.PreviewRateAsync(form, ct) }) : this.InvalidForm();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> AddRate(LogisticsRateEditDto form, CancellationToken ct)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			await _logistics.AddRateAsync(form, _me.UserNumberId, ct);
			return this.Saved("運費區間已新增");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ToggleRate(int id, bool isActive, CancellationToken ct)
		{
			await _logistics.SetRateActiveAsync(id, isActive, _me.UserNumberId, ct);
			return this.Saved(isActive ? "這段運費已啟用" : "這段運費已停用");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> DeleteRate(int id, CancellationToken ct)
		{
			await _logistics.DeleteRateAsync(id, _me.UserNumberId, ct);
			return this.Saved("這段運費已刪除");
		}
	}
}
