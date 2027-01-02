using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.SUP.Stock;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.SUP
{
	public class StockQueryService : IStockQueryService
	{
		private const int MaxExportRows = 10_000;

		private readonly tHerdDBContext _db;

		public StockQueryService(tHerdDBContext db) => _db = db;

		#region 庫存清單

		public async Task<(int Total, int Filtered, List<StockBatchRowDto> Rows)> GetBatchesAsync(StockBatchFilter filter, ListQuery list, CancellationToken ct = default)
		{
			var total = await _db.SupStockBatches.CountAsync(ct);
			var query = Filter(_db.SupStockBatches.AsNoTracking(), filter);
			var filtered = await query.CountAsync(ct);
			var rows = await Rows(Sort(query, list).Skip(list.Start).Take(list.Length)).ToListAsync(ct);
			return (total, filtered, rows);
		}

		public Task<List<StockBatchRowDto>> GetBatchesForExportAsync(StockBatchFilter filter, ListQuery list, CancellationToken ct = default)
			=> ExportAsync(Rows(Sort(Filter(_db.SupStockBatches.AsNoTracking(), filter), list)), ct);

		private static IQueryable<SupStockBatch> Filter(IQueryable<SupStockBatch> query, StockBatchFilter filter)
		{
			var today = TaiwanTime.Today;
			if (filter.Keyword?.Trim() is { Length: > 0 } keyword)
			{
				query = query.Where(b => b.Sku.SkuCode.Contains(keyword) || b.BatchNumber.Contains(keyword)
					|| b.Sku.Product.ProductName.Contains(keyword) || b.Sku.Product.Brand.BrandName.Contains(keyword));
			}
			if (filter.SupplierId is { } supplierId) query = query.Where(b => b.Sku.Product.Brand.SupplierId == supplierId);
			query = filter.Expire switch
			{
				"valid" => query.Where(b => b.ExpireDate >= today),
				"expired" => query.Where(b => b.ExpireDate < today),
				"unset" => query.Where(b => b.ExpireDate == null),
				_ => query
			};
			query = filter.Level switch
			{
				"danger" => query.Where(b => b.Sku.StockQty < b.Sku.SafetyStockQty),
				"low" => query.Where(b => b.Sku.StockQty >= b.Sku.SafetyStockQty && b.Sku.StockQty < b.Sku.ReorderPoint),
				_ => query
			};
			if (filter.From is { } from) query = query.Where(b => b.CreatedDate >= from.Date);
			if (filter.To?.DayAfter() is { } before) query = query.Where(b => b.CreatedDate < before);
			return query;
		}

		private static IQueryable<SupStockBatch> Sort(IQueryable<SupStockBatch> query, ListQuery list)
			=> (list.SortBy switch
			{
				"skuCode" => query.Sort(b => b.Sku.SkuCode, list.Descending),
				"batchNumber" => query.Sort(b => b.BatchNumber, list.Descending),
				"brandName" => query.Sort(b => b.Sku.Product.Brand.BrandName, list.Descending),
				"productName" => query.Sort(b => b.Sku.Product.ProductName, list.Descending),
				"expireDate" => query.Sort(b => b.ExpireDate, list.Descending),
				"qty" => query.Sort(b => b.Qty, list.Descending),
				"totalStock" => query.Sort(b => b.Sku.StockQty, list.Descending),
				"reorderPoint" => query.Sort(b => b.Sku.ReorderPoint, list.Descending),
				"safetyStockQty" => query.Sort(b => b.Sku.SafetyStockQty, list.Descending),
				_ => query.Sort(b => b.CreatedDate, list.Descending)
			}).ThenByDescending(b => b.StockBatchId);

		private static IQueryable<StockBatchRowDto> Rows(IQueryable<SupStockBatch> query)
			=> query.Select(b => new StockBatchRowDto
			{
				StockBatchId = b.StockBatchId,
				SkuCode = b.Sku.SkuCode,
				BatchNumber = b.BatchNumber,
				BrandName = b.Sku.Product.Brand.BrandName,
				ProductName = b.Sku.Product.ProductName,
				ManufactureDate = b.ManufactureDate,
				ExpireDate = b.ExpireDate,
				Qty = b.Qty,
				TotalStock = b.Sku.StockQty,
				ReorderPoint = b.Sku.ReorderPoint,
				SafetyStockQty = b.Sku.SafetyStockQty,
				CreatedDate = b.CreatedDate
			});

		public Task<StockBatchInfoDto?> GetBatchAsync(int id, CancellationToken ct = default)
			=> _db.SupStockBatches.AsNoTracking()
				.Where(b => b.StockBatchId == id)
				.Select(b => new StockBatchInfoDto
				{
					StockBatchId = b.StockBatchId,
					SkuCode = b.Sku.SkuCode,
					BatchNumber = b.BatchNumber,
					BrandName = b.Sku.Product.Brand.BrandName,
					ProductName = b.Sku.Product.ProductName,
					ManufactureDate = b.ManufactureDate,
					ExpireDate = b.ExpireDate,
					Qty = b.Qty,
					TotalStock = b.Sku.StockQty,
					ReorderPoint = b.Sku.ReorderPoint,
					SafetyStockQty = b.Sku.SafetyStockQty,
					CreatedDate = b.CreatedDate,
					MaxStockQty = b.Sku.MaxStockQty,
					LastRemark = b.SupStockHistories.OrderByDescending(h => h.StockHistoryId).Select(h => h.Remark).FirstOrDefault()
				})
				.FirstOrDefaultAsync(ct);

		#endregion

		#region 異動紀錄

		public async Task<(int Total, int Filtered, List<StockHistoryRowDto> Rows)> GetHistoryAsync(StockHistoryFilter filter, ListQuery list, CancellationToken ct = default)
		{
			var total = await _db.SupStockHistories.CountAsync(ct);
			var query = Filter(_db.SupStockHistories.AsNoTracking(), filter);
			var filtered = await query.CountAsync(ct);
			var rows = await Rows(Sort(query, list).Skip(list.Start).Take(list.Length)).ToListAsync(ct);
			return (total, filtered, rows);
		}

		public Task<List<StockHistoryRowDto>> GetHistoryForExportAsync(StockHistoryFilter filter, ListQuery list, CancellationToken ct = default)
			=> ExportAsync(Rows(Sort(Filter(_db.SupStockHistories.AsNoTracking(), filter), list)), ct);

		public Task<StockHistoryRowDto?> GetHistoryRowAsync(int id, CancellationToken ct = default)
			=> Rows(_db.SupStockHistories.AsNoTracking().Where(h => h.StockHistoryId == id)).FirstOrDefaultAsync(ct);

		public async Task SaveRemarkAsync(StockRemarkDto form, CancellationToken ct = default)
		{
			var remark = form.Remark?.Trim() ?? "";
			var updated = await _db.SupStockHistories.Where(h => h.StockHistoryId == form.StockHistoryId)
				.ExecuteUpdateAsync(set => set.SetProperty(h => h.Remark, remark), ct);
			if (updated == 0) throw new UserFacingException("找不到這筆異動紀錄，請重新整理");
		}

		private IQueryable<SupStockHistory> Filter(IQueryable<SupStockHistory> query, StockHistoryFilter filter)
		{
			if (filter.Keyword?.Trim() is { Length: > 0 } keyword)
			{
				var name = keyword.Replace(" ", "");
				query = query.Where(h => h.StockBatch.Sku.SkuCode.Contains(keyword) || h.StockBatch.BatchNumber.Contains(keyword)
					|| h.StockBatch.Sku.Product.ProductName.Contains(keyword) || h.StockBatch.Sku.Product.Brand.BrandName.Contains(keyword)
					|| h.Remark.Contains(keyword)
					|| _db.AspNetUsers.Any(u => u.UserNumberId == h.Reviser && (u.LastName + u.FirstName).Contains(name)));
			}
			if (filter.SupplierId is { } supplierId) query = query.Where(h => h.StockBatch.Sku.Product.Brand.SupplierId == supplierId);
			if (!string.IsNullOrEmpty(filter.Type)) query = query.Where(h => h.ChangeType == filter.Type);
			if (filter.From is { } from) query = query.Where(h => h.RevisedDate >= from.Date);
			if (filter.To?.DayAfter() is { } before) query = query.Where(h => h.RevisedDate < before);
			return query;
		}

		private static IQueryable<SupStockHistory> Sort(IQueryable<SupStockHistory> query, ListQuery list)
			=> (list.SortBy switch
			{
				"skuCode" => query.Sort(h => h.StockBatch.Sku.SkuCode, list.Descending),
				"batchNumber" => query.Sort(h => h.StockBatch.BatchNumber, list.Descending),
				"productName" => query.Sort(h => h.StockBatch.Sku.Product.ProductName, list.Descending),
				"typeText" => query.Sort(h => h.ChangeType, list.Descending),
				"change" => query.Sort(h => h.AfterQty - h.BeforeQty, list.Descending),
				"reviser" => query.Sort(h => h.Reviser, list.Descending),
				_ => query.Sort(h => h.RevisedDate, list.Descending)
			}).ThenByDescending(h => h.StockHistoryId);

		private IQueryable<StockHistoryRowDto> Rows(IQueryable<SupStockHistory> query)
			=> query.Select(h => new StockHistoryRowDto
			{
				StockHistoryId = h.StockHistoryId,
				SkuCode = h.StockBatch.Sku.SkuCode,
				BatchNumber = h.StockBatch.BatchNumber,
				BrandName = h.StockBatch.Sku.Product.Brand.BrandName,
				ProductName = h.StockBatch.Sku.Product.ProductName,
				ChangeType = h.ChangeType,
				BeforeQty = h.BeforeQty ?? 0,
				AfterQty = h.AfterQty ?? 0,
				RevisedDate = h.RevisedDate,
				ReviserId = h.Reviser,
				ReviserName = _db.AspNetUsers.Where(u => u.UserNumberId == h.Reviser).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
				Remark = h.Remark
			});

		#endregion

		#region 庫存操作的選單

		public Task<List<StockBrandDto>> GetBrandsAsync(CancellationToken ct = default)
			=> _db.SupBrands.AsNoTracking().OrderBy(b => b.BrandName).ThenBy(b => b.BrandId)
				.Select(b => new StockBrandDto(b.BrandId, b.BrandName, b.Supplier == null ? null : b.Supplier.IsActive))
				.ToListAsync(ct);

		public Task<List<StockProductDto>> GetProductsAsync(int brandId, CancellationToken ct = default)
			=> _db.ProdProducts.AsNoTracking().Where(p => p.BrandId == brandId)
				.OrderByDescending(p => p.IsPublished).ThenBy(p => p.ProductName).ThenBy(p => p.ProductId)
				.Select(p => new StockProductDto(p.ProductId, p.ProductName, p.IsPublished))
				.ToListAsync(ct);

		public Task<List<StockSkuDto>> GetSkusAsync(int productId, CancellationToken ct = default)
			=> _db.ProdProductSkus.AsNoTracking().Where(s => s.ProductId == productId && s.IsActive)
				.OrderBy(s => s.SkuCode)
				.Select(s => new StockSkuDto
				{
					SkuId = s.SkuId,
					SkuCode = s.SkuCode,
					Options = s.SpecificationOptions.OrderBy(o => o.OrderSeq).Select(o => o.OptionName).ToList(),
					StockQty = s.StockQty,
					BatchQty = s.SupStockBatches.Sum(b => b.Qty),
					MaxStockQty = s.MaxStockQty,
					ReorderPoint = s.ReorderPoint,
					SafetyStockQty = s.SafetyStockQty,
					ShelfLifeDays = s.ShelfLifeDays
				})
				.ToListAsync(ct);

		#endregion

		private static async Task<List<T>> ExportAsync<T>(IQueryable<T> query, CancellationToken ct)
		{
			var rows = await query.Take(MaxExportRows + 1).ToListAsync(ct);
			return rows.Count switch
			{
				0 => throw new UserFacingException("沒有符合條件的資料可以匯出"),
				> MaxExportRows => throw new UserFacingException($"符合條件的資料超過 {MaxExportRows:N0} 筆，請縮小查詢範圍再匯出"),
				_ => rows
			};
		}
	}
}
