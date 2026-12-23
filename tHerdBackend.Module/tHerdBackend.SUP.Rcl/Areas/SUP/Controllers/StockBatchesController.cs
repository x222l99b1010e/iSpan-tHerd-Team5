using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.SUP.Stock;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.SUP.Rcl.Services;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.SUP.Rcl.Areas.SUP.Controllers
{
	/// <summary>庫存清單、異動紀錄與庫存操作。每一次數量變動都經過 IStockService，會留下異動紀錄</summary>
	[Area("SUP")]
	public class StockBatchesController : Controller
	{
		private readonly IStockQueryService _query;
		private readonly IStockService _stock;
		private readonly ISupplierService _suppliers;
		private readonly ICurrentUser _me;

		public StockBatchesController(IStockQueryService query, IStockService stock, ISupplierService suppliers, ICurrentUser me)
		{
			_query = query;
			_stock = stock;
			_suppliers = suppliers;
			_me = me;
		}

		#region 庫存清單

		[HttpGet]
		public async Task<IActionResult> Index(CancellationToken ct) => View(await _suppliers.GetOptionsAsync(ct));

		[HttpGet]
		public async Task<IActionResult> List([FromQuery] DataTableRequest? request, [FromQuery] StockBatchFilter filter, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows) = await _query.GetBatchesAsync(filter, list, ct);
			return this.ListPage(list, total, filtered, rows);
		}

		/// <summary>匯出目前查詢條件的全部資料，順序和畫面相同</summary>
		[HttpGet]
		public async Task<IActionResult> Export(string format, [FromQuery] DataTableRequest? request, [FromQuery] StockBatchFilter filter, CancellationToken ct)
			=> this.Export(format, "庫存清單", await _query.GetBatchesForExportAsync(filter, ListQuery.From(request), ct),
				new ExportColumn<StockBatchRowDto>("SKU", r => r.SkuCode, 2.2f),
				new("批號", r => r.BatchNumber, 2),
				new("品牌", r => r.BrandName, 1.6f),
				new("商品", r => r.ProductName, 4),
				new("製造日期", r => Day(r.ManufactureDate), 0),
				new("到期日", r => Day(r.ExpireDate), 1.2f),
				new("是否過期", r => r.ExpireDate == null ? "未設定到期日" : r.IsExpired ? "已過期" : "未過期", 0),
				new("批號庫存", r => r.Qty, .9f),
				new("SKU 總庫存", r => r.TotalStock),
				new("再訂購點", r => r.ReorderPoint, 0),
				new("安全庫存量", r => r.SafetyStockQty, 0),
				new("庫存狀態", r => r.LevelText, 1.2f),
				new("入庫時間", r => r.CreatedDate, 1.5f));

		#endregion

		#region 異動紀錄

		[HttpGet]
		public async Task<IActionResult> History(CancellationToken ct) => View(await _suppliers.GetOptionsAsync(ct));

		[HttpGet]
		public async Task<IActionResult> HistoryList([FromQuery] DataTableRequest? request, [FromQuery] StockHistoryFilter filter, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows) = await _query.GetHistoryAsync(filter, list, ct);
			return this.ListPage(list, total, filtered, rows);
		}

		[HttpGet]
		public async Task<IActionResult> ExportHistory(string format, [FromQuery] DataTableRequest? request, [FromQuery] StockHistoryFilter filter, CancellationToken ct)
			=> this.Export(format, "庫存異動紀錄", await _query.GetHistoryForExportAsync(filter, ListQuery.From(request), ct),
				new ExportColumn<StockHistoryRowDto>("異動時間", r => r.RevisedDate, 1.5f),
				new("類型", r => r.TypeText),
				new("SKU", r => r.SkuCode, 2.2f),
				new("批號", r => r.BatchNumber, 2),
				new("品牌", r => r.BrandName, 1.5f),
				new("商品", r => r.ProductName, 3.5f),
				new("異動前", r => r.BeforeQty, .8f),
				new("增減", r => r.Change, .8f),
				new("異動後", r => r.AfterQty, .8f),
				new("異動人員", r => r.Reviser, 1.4f),
				new("備註", r => r.Remark, 2.5f));

		[HttpGet]
		public async Task<IActionResult> Remark(int id, CancellationToken ct)
			=> await _query.GetHistoryRowAsync(id, ct) is { } row ? PartialView("_Remark", row) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> SaveRemark(StockRemarkDto form, CancellationToken ct)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			await _query.SaveRemarkAsync(form, ct);
			return this.Saved("備註已儲存");
		}

		#endregion

		#region 庫存操作（入庫、減少）

		[HttpGet]
		public async Task<IActionResult> Move(CancellationToken ct)
		{
			ViewData["Brands"] = await _query.GetBrandsAsync(ct);
			return PartialView("_Move", new StockMoveDto());
		}

		[HttpGet]
		public async Task<IActionResult> Products(int brandId, CancellationToken ct) => Json(await _query.GetProductsAsync(brandId, ct));

		[HttpGet]
		public async Task<IActionResult> Skus(int productId, CancellationToken ct) => Json(await _query.GetSkusAsync(productId, ct));

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Move(StockMoveDto form, CancellationToken ct)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			if (form.Operation == StockActions.Decrease)
			{
				var decreased = await _stock.DecreaseAsync(form.SkuId!.Value, form.Qty!.Value, _me.UserNumberId, form.Remark, ct);
				return this.Saved(string.Join('\n', decreased.Batches.Select(b => $"批號 {b.BatchNumber}：{b.Before} → {b.After}")
					.Prepend($"已減少 {form.Qty} 件，SKU 總庫存剩 {decreased.TotalStock}")));
			}
			if (form.Operation is not (StockActions.Purchase or StockActions.Increase)) throw new UserFacingException("請選擇要做的操作");

			var added = await _stock.StockInAsync(new StockInDto
			{
				SkuId = form.SkuId!.Value,
				Qty = form.Qty!.Value,
				Type = form.Operation == StockActions.Purchase ? StockMovementTypes.Purchase : StockMovementTypes.Adjust,
				ManufactureDate = form.ManufactureDate,
				ExpireDate = form.ExpireDate,
				Remark = form.Remark
			}, _me.UserNumberId, ct);
			return this.Saved($"已建立批號 {added.Batches[0].BatchNumber}，增加 {form.Qty} 件，SKU 總庫存 {added.TotalStock}");
		}

		/// <summary>調整一個批號</summary>
		[HttpGet]
		public async Task<IActionResult> MoveBatch(int id, CancellationToken ct)
		{
			if (await _query.GetBatchAsync(id, ct) is not { } batch) return NotFound();
			ViewData["Batch"] = batch;
			return PartialView("_MoveBatch", new StockBatchMoveDto { StockBatchId = id });
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> MoveBatch(StockBatchMoveDto form, CancellationToken ct)
		{
			if (!ModelState.IsValid) return this.InvalidForm();
			var change = await _stock.ChangeBatchAsync(form, _me.UserNumberId, ct);
			var batch = change.Batches[0];
			return this.Saved($"批號 {batch.BatchNumber}：{batch.Before} → {batch.After}");
		}

		#endregion

		#region 匯入

		[HttpGet]
		public IActionResult Import() => PartialView("_Import");

		[HttpGet]
		public IActionResult ImportTemplate(string format)
		{
			var today = TaiwanTime.Today;
			return this.Export(format, "庫存匯入範本", [today],
				new ExportColumn<DateTime>("SKU", _ => "AN-Y-P1180-0002-M"),
				new("數量", _ => 20),
				new("製造日期", day => Day(day)),
				new("到期日", day => Day(day.AddYears(1))),
				new("備註", _ => $"{StockImportFile.ExampleMark}，匯入時會略過這一列"));
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Import(IFormFile? file, CancellationToken ct)
		{
			var rows = await StockImportFile.ReadAsync(file, ct);
			await _stock.ImportAsync(rows, _me.UserNumberId, ct);
			return this.Saved($"已匯入 {rows.Count} 列，共增加 {rows.Sum(r => r.Qty):N0} 件，每列各建立一個新批號");
		}

		#endregion

		private static DateOnly? Day(DateTime? date) => date == null ? null : DateOnly.FromDateTime(date.Value);
	}
}
