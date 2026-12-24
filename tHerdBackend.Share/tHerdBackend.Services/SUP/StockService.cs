using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.SUP.Stock;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.SUP
{
	public class StockService : IStockService
	{
		private const int MaxImportProblems = 20;

		private readonly tHerdDBContext _db;

		public StockService(tHerdDBContext db) => _db = db;

		public Task<StockChangeDto> StockInAsync(StockInDto input, int userId, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				ArgumentOutOfRangeException.ThrowIfNegativeOrZero(input.Qty);
				// 先鎖流水號再鎖 SKU，匯入也是同樣順序，兩邊同時進行時才不會互等
				await LockBatchNumbersAsync(ct);
				var sku = await LockSkuAsync(input.SkuId, ct);
				if (!sku.IsActive) throw new UserFacingException($"SKU「{sku.SkuCode}」已停用，不能入庫");
				if (input.Type == StockMovementTypes.Purchase) CheckSupplier(sku.Product.Brand);
				CheckRoom(sku, input.Qty);

				var batch = new SupStockBatch
				{
					SkuId = sku.SkuId,
					BatchNumber = await NextBatchNumberAsync(sku.Product.Brand.BrandCode, ct),
					ManufactureDate = input.ManufactureDate,
					ExpireDate = input.ExpireDate,
					Creator = userId,
					CreatedDate = TaiwanTime.Now
				};
				_db.SupStockBatches.Add(batch);

				var change = new StockChangeDto();
				Apply(change, sku, batch, input.Qty, input.Type, userId, input.Remark, null);
				await _db.SaveChangesAsync(ct);
				return change;
			}, ct);

		public Task<StockChangeDto> DecreaseAsync(int skuId, int qty, int userId, string? remark, CancellationToken ct = default)
			=> DeductAsync(skuId, qty, StockMovementTypes.Adjust, userId, remark, null, ct);

		public Task<StockChangeDto> SellAsync(int orderItemId, int skuId, int qty, int userId, string? remark, CancellationToken ct = default)
			=> DeductAsync(skuId, qty, StockMovementTypes.Sale, userId, remark, orderItemId, ct);

		public Task<StockChangeDto> ReshipAsync(int orderItemId, int skuId, int qty, int userId, string? remark, CancellationToken ct = default)
			=> DeductAsync(skuId, qty, StockMovementTypes.Reship, userId, remark, orderItemId, ct);

		private Task<StockChangeDto> DeductAsync(int skuId, int qty, string type, int userId, string? remark, int? orderItemId, CancellationToken ct)
			=> _db.InTransactionAsync(async () =>
			{
				ArgumentOutOfRangeException.ThrowIfNegativeOrZero(qty);
				var sku = await LockSkuAsync(skuId, ct);
				var batches = await LoadBatchesAsync(skuId, ct);
				var today = TaiwanTime.Today;
				var usable = type is StockMovementTypes.Sale or StockMovementTypes.Reship ? batches.Where(b => !(b.ExpireDate < today)).ToList() : batches;

				var available = Math.Min(usable.Sum(b => b.Qty), sku.StockQty);
				if (available < qty)
				{
					var expired = batches.Sum(b => b.Qty) - usable.Sum(b => b.Qty);
					throw new UserFacingException($"SKU「{sku.SkuCode}」庫存不足，最多只能減少 {available}"
						+ (expired > 0 ? $"（另有 {expired} 件已過期，不能出貨）" : ""));
				}

				var change = new StockChangeDto();
				var remaining = qty;
				foreach (var batch in usable)
				{
					var taken = Math.Min(batch.Qty, remaining);
					Apply(change, sku, batch, -taken, type, userId, remark, orderItemId);
					remaining -= taken;
					if (remaining == 0) break;
				}
				await _db.SaveChangesAsync(ct);
				return change;
			}, ct);

		public Task ReturnAsync(int orderItemId, int skuId, int qty, int userId, string? remark, CancellationToken ct = default)
			=> PutBackAsync(orderItemId, skuId, qty, allowExpired: false, userId, remark, ct);

		public Task RestoreUnshippedAsync(int orderItemId, int skuId, int qty, int userId, string? remark, CancellationToken ct = default)
			=> PutBackAsync(orderItemId, skuId, qty, allowExpired: true, userId, remark, ct);

		// 貨已經回來了，超過最大庫存量也要入帳
		private Task PutBackAsync(int orderItemId, int skuId, int qty, bool allowExpired, int userId, string? remark, CancellationToken ct)
			=> _db.InTransactionAsync(async () =>
			{
				ArgumentOutOfRangeException.ThrowIfNegativeOrZero(qty);
				var sku = await LockSkuAsync(skuId, ct);
				var returnable = await ReturnableAsync(orderItemId, skuId, ct);
				var expired = allowExpired ? [] : returnable.Where(r => r.Batch.ExpireDate < TaiwanTime.Today).ToList();

				var change = new StockChangeDto();
				var remaining = qty;
				foreach (var (batch, left) in returnable.Except(expired))
				{
					var back = Math.Min(left, remaining);
					if (back == 0) break;
					Apply(change, sku, batch, back, StockMovementTypes.Return, userId, remark, orderItemId);
					remaining -= back;
				}
				if (remaining > 0 && expired.Count > 0)
				{
					var batch = expired[0].Batch;
					throw new UserFacingException($"SKU「{sku.SkuCode}」出貨的批號 {batch.BatchNumber} 已經在 {batch.ExpireDate:yyyy/MM/dd} 過期，不能加回庫存"
						+ (qty > remaining ? $"，最多只能加回 {qty - remaining} 件" : ""));
				}
				sku.StockQty += remaining;
				await _db.SaveChangesAsync(ct);
				return change;
			}, ct);

		/// <summary>這筆訂單明細賣出時從每個批號出庫、還沒退回的數量，依當初出庫的順序。補寄出庫的不算</summary>
		private async Task<List<(SupStockBatch Batch, int Qty)>> ReturnableAsync(int orderItemId, int skuId, CancellationToken ct)
		{
			var movements = await _db.SupStockHistories.AsNoTracking()
				.Where(h => h.OrderItemId == orderItemId && h.StockBatch.SkuId == skuId
					&& (h.ChangeType == StockMovementTypes.Sale || h.ChangeType == StockMovementTypes.Return))
				.OrderBy(h => h.StockHistoryId)
				.Select(h => new { BatchId = h.StockBatchId!.Value, Sold = (h.BeforeQty ?? 0) - (h.AfterQty ?? 0) })
				.ToListAsync(ct);
			var left = movements.GroupBy(m => m.BatchId)
				.Select(g => (BatchId: g.Key, Qty: g.Sum(m => m.Sold)))
				.Where(b => b.Qty > 0)
				.ToList();
			var ids = left.ConvertAll(b => b.BatchId);
			var batches = await _db.SupStockBatches.Where(b => ids.Contains(b.StockBatchId)).ToDictionaryAsync(b => b.StockBatchId, ct);
			return left.ConvertAll(b => (batches[b.BatchId], b.Qty));
		}

		public Task<StockChangeDto> ChangeBatchAsync(StockBatchMoveDto form, int userId, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				const string notFound = "找不到這個批號，請重新整理";
				var qty = form.Qty ?? 0;
				ArgumentOutOfRangeException.ThrowIfNegativeOrZero(qty);
				var skuId = await _db.SupStockBatches.Where(b => b.StockBatchId == form.StockBatchId).Select(b => (int?)b.SkuId).FirstOrDefaultAsync(ct)
					?? throw new UserFacingException(notFound);
				var sku = await LockSkuAsync(skuId, ct);
				var batch = await _db.SupStockBatches.FirstOrDefaultAsync(b => b.StockBatchId == form.StockBatchId, ct)
					?? throw new UserFacingException(notFound);

				var change = new StockChangeDto();
				switch (form.Operation)
				{
					case StockActions.Increase:
						CheckRoom(sku, qty);
						Apply(change, sku, batch, qty, StockMovementTypes.Adjust, userId, form.Remark, null);
						break;
					case StockActions.Decrease:
						CheckRemovable(sku, batch, qty);
						Apply(change, sku, batch, -qty, StockMovementTypes.Adjust, userId, form.Remark, null);
						break;
					case StockActions.Expire:
						if (!(batch.ExpireDate < TaiwanTime.Today)) throw new UserFacingException("這個批號還沒過期，不能報廢");
						CheckRemovable(sku, batch, qty);
						Apply(change, sku, batch, -qty, StockMovementTypes.Expire, userId, form.Remark, null);
						break;
					default:
						throw new UserFacingException("請選擇要做的操作");
				}
				await _db.SaveChangesAsync(ct);
				return change;
			}, ct);

		public async Task ImportAsync(IReadOnlyList<StockImportRowDto> rows, int userId, CancellationToken ct = default)
		{
			var codes = rows.Select(r => r.SkuCode).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
			var skus = (await _db.ProdProductSkus.AsNoTracking()
					.Where(s => codes.Contains(s.SkuCode))
					.Select(s => new { s.SkuId, s.SkuCode, s.ShelfLifeDays })
					.ToListAsync(ct))
				.ToDictionary(s => s.SkuCode, StringComparer.OrdinalIgnoreCase);

			await _db.InTransactionAsync(async () =>
			{
				await LockBatchNumbersAsync(ct);
				var problems = new List<string>();
				foreach (var row in rows)
				{
					try
					{
						if (row.Error != null) throw new UserFacingException(row.Error);
						if (!skus.TryGetValue(row.SkuCode, out var sku)) throw new UserFacingException("找不到這個 SKU");

						var expireDate = row.ExpireDate ?? (sku.ShelfLifeDays > 0 ? row.ManufactureDate?.AddDays(sku.ShelfLifeDays) : null);
						if (expireDate < TaiwanTime.Today) throw new UserFacingException($"{expireDate:yyyy/MM/dd} 已經過期，不能入庫");

						await StockInAsync(new StockInDto
						{
							SkuId = sku.SkuId,
							Qty = row.Qty,
							ManufactureDate = row.ManufactureDate,
							ExpireDate = expireDate,
							Remark = row.Remark
						}, userId, ct);
					}
					catch (UserFacingException ex)
					{
						problems.Add($"第 {row.Row} 列 {row.SkuCode}：{ex.Message}");
					}
				}
				if (problems.Count > 0) throw new UserFacingException(Summarize(problems));
				return true;
			}, ct);
		}

		private static string Summarize(List<string> problems)
		{
			var lines = problems.Take(MaxImportProblems)
				.Prepend($"有 {problems.Count} 列有問題，這次沒有匯入任何資料。修正後重新上傳同一個檔案即可。\n");
			if (problems.Count > MaxImportProblems) lines = lines.Append($"……另外還有 {problems.Count - MaxImportProblems} 列");
			return string.Join('\n', lines);
		}

		#region 檢查

		private static void CheckSupplier(SupBrand brand)
		{
			if (brand.Supplier == null) throw new UserFacingException($"品牌「{brand.BrandName}」還沒有設定供應商，不能採購入庫");
			if (!brand.Supplier.IsActive) throw new UserFacingException($"供應商「{brand.Supplier.SupplierName}」已停用，不能採購入庫");
		}

		private static void CheckRoom(ProdProductSku sku, int qty)
		{
			if (StockRoom.Left(sku.MaxStockQty, sku.StockQty) is { } room && room < qty)
				throw new UserFacingException($"SKU「{sku.SkuCode}」最多只能再增加 {room}（目前 {sku.StockQty}，最大庫存量 {sku.MaxStockQty}）");
		}

		private static void CheckRemovable(ProdProductSku sku, SupStockBatch batch, int qty)
		{
			var most = Math.Min(batch.Qty, sku.StockQty);
			if (most < qty) throw new UserFacingException($"這個批號最多只能減少 {most}");
		}

		#endregion

		#region 交易、鎖與寫入

		/// <summary>鎖住 SKU（同一個 SKU 的異動排隊執行）後讀最新資料</summary>
		private async Task<ProdProductSku> LockSkuAsync(int skuId, CancellationToken ct)
		{
			await _db.Database.ExecuteSqlAsync($"SELECT SkuId FROM PROD_ProductSku WITH (UPDLOCK, HOLDLOCK) WHERE SkuId = {skuId}", ct);
			var sku = await _db.ProdProductSkus
				.Include(s => s.Product).ThenInclude(p => p.Brand).ThenInclude(b => b.Supplier)
				.FirstOrDefaultAsync(s => s.SkuId == skuId, ct)
				?? throw new UserFacingException("找不到這個 SKU，請重新整理");
			// 同一個請求先前讀過的 SKU 會拿到追蹤中的舊值，以鎖住之後的為準
			await _db.Entry(sku).ReloadAsync(ct);
			return sku;
		}

		/// <summary>還有數量的批號，先到期的在前，沒有到期日的排最後</summary>
		private async Task<List<SupStockBatch>> LoadBatchesAsync(int skuId, CancellationToken ct)
		{
			// 查詢條件在資料庫比對，追蹤中的批號則保留這次交易改過的數量，所以載入後要再濾一次
			var batches = await _db.SupStockBatches
				.Where(b => b.SkuId == skuId && b.Qty > 0)
				.OrderBy(b => b.ExpireDate ?? DateTime.MaxValue).ThenBy(b => b.CreatedDate).ThenBy(b => b.StockBatchId)
				.ToListAsync(ct);
			return batches.Where(b => b.Qty > 0).ToList();
		}

		private async Task LockBatchNumbersAsync(CancellationToken ct)
		{
			var result = await _db.Database.SqlQueryRaw<int>(
				"""
				DECLARE @result int;
				EXEC @result = sp_getapplock @Resource = 'SUP_StockBatchNumber', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
				SELECT @result AS Value;
				""").ToListAsync(ct);
			if (result[0] < 0) throw new UserFacingException("現在有其他人正在入庫，請稍後再試");
		}

		/// <summary>批號：品牌簡碼＋日期＋當天流水號，流水號所有品牌共用</summary>
		private async Task<string> NextBatchNumberAsync(string brandCode, CancellationToken ct)
		{
			var today = TaiwanTime.Today;
			var numbers = await _db.SupStockBatches
				.Where(b => b.CreatedDate >= today && b.CreatedDate < today.AddDays(1))
				.Select(b => b.BatchNumber)
				.ToListAsync(ct);
			var last = numbers.Select(n => int.TryParse(n.Split('-').Last(), out var seq) ? seq : 0).DefaultIfEmpty(0).Max();
			return $"{brandCode.Trim()}{today:yyyyMMdd}-{last + 1:000}";
		}

		/// <summary>批號、SKU 一起加減並寫異動紀錄。change 正數是增加；紀錄的 ChangeQty 一律存正數，方向看前後數量</summary>
		private void Apply(StockChangeDto result, ProdProductSku sku, SupStockBatch batch, int change, string type, int userId, string? remark, int? orderItemId)
		{
			var now = TaiwanTime.Now;
			var before = batch.Qty;
			batch.Qty += change;
			batch.Reviser = userId;
			batch.RevisedDate = now;
			sku.StockQty += change;

			_db.SupStockHistories.Add(new SupStockHistory
			{
				StockBatch = batch,
				OrderItemId = orderItemId,
				ChangeType = type,
				ChangeQty = Math.Abs(change),
				BeforeQty = before,
				AfterQty = batch.Qty,
				Reviser = userId,
				RevisedDate = now,
				Remark = remark?.Trim() ?? ""
			});

			result.TotalStock = sku.StockQty;
			result.Batches.Add(new StockBatchChangeDto(batch.BatchNumber, before, batch.Qty));
		}

		#endregion
	}
}
