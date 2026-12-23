using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.ORD.Rcl.Areas.ORD.Controllers
{
	/// <summary>訂單清單、明細、狀態修改與出貨單</summary>
	[Area("ORD")]
	public class OrdersController : Controller
	{
		private readonly IOrderAdminService _orders;
		private readonly ICurrentUser _me;

		public OrdersController(IOrderAdminService orders, ICurrentUser me)
		{
			_orders = orders;
			_me = me;
		}

		[HttpGet]
		public async Task<IActionResult> Index(CancellationToken ct) => View(await _orders.GetOptionsAsync(ct));

		[HttpGet]
		public async Task<IActionResult> List([FromQuery] DataTableRequest? request, [FromQuery] OrderFilter filter, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows) = await _orders.GetListAsync(filter, list, ct);
			return this.ListPage(list, total, filtered, rows);
		}

		[HttpGet]
		public async Task<IActionResult> Details(int id, CancellationToken ct)
			=> (await _orders.GetDetailsAsync([id], ct)).FirstOrDefault() is { } order ? PartialView("_Details", order) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ChangeStatus(OrderStatusChangeDto change, CancellationToken ct)
			=> ModelState.IsValid ? this.Saved(await _orders.ChangeStatusAsync(change, _me.UserNumberId, ct)) : this.InvalidForm();

		[HttpGet]
		public async Task<IActionResult> Bulk(CancellationToken ct)
		{
			ViewData["Options"] = await _orders.GetOptionsAsync(ct);
			return PartialView("_Bulk", new OrderBulkStatusDto());
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Bulk(OrderBulkStatusDto form, CancellationToken ct)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			var result = await _orders.ChangeStatusAsync(form, _me.UserNumberId, ct);

			// 一張都沒改成，等於失敗，視窗留著讓使用者重選
			var skipped = Lines("不能修改", result.Skipped);
			if (result.Updated == 0) throw new UserFacingException(string.Join('\n', skipped));
			return this.Saved(string.Join('\n', skipped
				.Prepend(result.TrackingNumbers.Count > 0 ? $"新產生 {result.TrackingNumbers.Count} 個出貨單號" : null)
				.Prepend($"已修改 {result.Updated} 張訂單")
				.Where(line => line != null)));
		}

		// 訊息最多列 10 筆，其餘只給筆數
		private static IEnumerable<string?> Lines(string title, IReadOnlyList<string> items)
		{
			const int max = 10;
			if (items.Count == 0) return [];
			var lines = items.Take(max).Prepend($"{title} {items.Count} 張：");
			return items.Count > max ? lines.Append($"…另外 {items.Count - max} 張") : lines;
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ToggleVisible(int id, bool isActive, CancellationToken ct)
		{
			await _orders.SetVisibleAsync(id, isActive, ct);
			return this.Saved(isActive ? "會員看得到這張訂單" : "會員看不到這張訂單");
		}

		/// <summary>出貨單，照勾選的順序列印</summary>
		[HttpGet]
		public async Task<IActionResult> Print([FromQuery] List<int> ids, CancellationToken ct)
		{
			var orders = await _orders.GetDetailsAsync(ids, ct);
			return orders.Count == 0 ? NotFound() : View(orders);
		}
	}
}
