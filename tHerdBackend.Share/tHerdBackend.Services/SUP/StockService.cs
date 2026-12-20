using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Infra.Models;
using Microsoft.EntityFrameworkCore;
using SupStockHistory = tHerdBackend.Infra.Models.SupStockHistory;
using tHerdBackend.Core.DTOs.SUP.Stock;


namespace tHerdBackend.Services.SUP
{
	public class StockService : IStockService
	{
		private readonly tHerdDBContext _context;
		private readonly List<(SupStockMovementDto Movement, SupStockBatch Batch)> _pendingMovements = new();
		public StockService(tHerdDBContext context) => _context = context;

		// 異動類型與方向：Purchase、Return 只能增加；Sale、Expire 只能減少；Adjust 兩者皆可
		private static readonly HashSet<string> AddTypes = new() { "Purchase", "Adjust", "Return" };
		private static readonly HashSet<string> DeductTypes = new() { "Sale", "Adjust", "Expire" };

		public const int MaxRemarkLength = 500; // SUP_StockHistory.Remark nvarchar(500)

		/// <summary>
		/// 庫存異動服務
		/// 支援：
		/// Purchase (採購入庫，加到指定批號)
		/// Adjust   (手動調整 +：加到指定批號；-：FIFO 扣)
		/// Sale     (銷售出庫，FIFO 扣，要帶訂單明細)
		/// Return   (退貨入庫，回到該訂單明細出庫的批號，要帶訂單明細)
		/// Expire   (到期報廢，FIFO 扣)
		/// FIFO：有效期最早的先出，沒有效期的排最後，同效期先建檔先出。
		/// 數量不夠、找不到批號、類型與方向不符時回失敗，不做任何異動；
		/// 整段在交易內執行並鎖住該 SKU，呼叫端已開交易時沿用呼叫端的交易。
		/// </summary>
		public async Task<StockAdjustResultDto> AdjustStockAsync(
			int batchId,
			int skuId,
			int changeQty,        // 正整數
			bool isAdd,
			string movementType,  // "Purchase", "Adjust", "Sale", "Return", "Expire"
			int reviserId,
			string remark,
			int? orderItemId = null // 銷售/退貨要傳訂單明細編號
		)
		{
			var result = new StockAdjustResultDto { SkuId = skuId };

			var error = ValidateCommon(changeQty, isAdd, movementType, reviserId, remark);
			if (error != null)
				return Fail(result, error);
			if ((movementType == "Sale" || movementType == "Return") && (orderItemId ?? 0) <= 0)
				return Fail(result, "銷售出庫與退貨入庫必須指定訂單明細");

			return await RunInTransactionAsync(result, async () =>
			{
				var sku = await LoadLockedSkuAsync(skuId);
				if (sku == null)
					return "找不到 SKU 資料";

				remark = remark?.Trim() ?? string.Empty;

				if (isAdd && movementType != "Return")
				{
					var batch = await _context.SupStockBatches.FirstOrDefaultAsync(b => b.StockBatchId == batchId);
					if (batch == null || batch.SkuId != sku.SkuId)
						return $"找不到這個 SKU 的批號 {batchId}";

					var capacityError = CheckCapacity(sku, changeQty);
					if (capacityError != null)
						return capacityError;

					AddToBatch(batch, sku, changeQty, reviserId, movementType, remark, orderItemId, result);
				}
				else if (!isAdd)
				{
					var batches = await LoadFifoBatchesAsync(sku.SkuId);
					var batchTotal = batches.Sum(b => b.Qty);
					var available = Math.Min(batchTotal, sku.StockQty);
					if (available < changeQty)
						return $"庫存不足：批號合計 {batchTotal}、SKU 庫存 {sku.StockQty}，最多可扣 {available}";

					DeductFifo(batches, sku, changeQty, reviserId, movementType, remark, orderItemId, result);
				}
				else
				{
					// 退貨：只能退回這筆訂單明細、這個 SKU 實際出庫過的批號，且不能超過已出庫未退回的數量
					var item = await _context.OrdOrderItems.AsNoTracking()
						.FirstOrDefaultAsync(i => i.OrderItemId == orderItemId);
					if (item == null || item.SkuId != sku.SkuId)
						return "訂單明細不存在或不是這個 SKU";

					var histories = await _context.SupStockHistories
						.Where(h => h.OrderItemId == orderItemId
							&& h.StockBatchId != null
							&& (h.ChangeType == "Sale" || h.ChangeType == "Return")
							&& h.StockBatch.SkuId == sku.SkuId)
						.Select(h => new { StockBatchId = h.StockBatchId!.Value, h.ChangeType, h.ChangeQty, h.StockHistoryId })
						.ToListAsync();

					var soldByBatch = histories.Where(h => h.ChangeType == "Sale")
						.GroupBy(h => h.StockBatchId)
						.Select(g => new { BatchId = g.Key, Qty = g.Sum(x => Math.Abs(x.ChangeQty ?? 0)), FirstId = g.Min(x => x.StockHistoryId) })
						.OrderBy(x => x.FirstId)
						.ToList();
					var returnedByBatch = histories.Where(h => h.ChangeType == "Return")
						.GroupBy(h => h.StockBatchId)
						.ToDictionary(g => g.Key, g => g.Sum(x => Math.Abs(x.ChangeQty ?? 0)));

					var returnable = soldByBatch.Sum(s => s.Qty) - returnedByBatch.Values.Sum();
					if (returnable <= 0)
						return "這筆訂單明細沒有可退回的出庫紀錄";
					if (changeQty > returnable)
						return $"退貨數量超過已出庫未退回的數量（最多 {returnable}）";

					var capacityError = CheckCapacity(sku, changeQty);
					if (capacityError != null)
						return capacityError;

					var batchIds = soldByBatch.Select(s => s.BatchId).ToList();
					var batchMap = await _context.SupStockBatches
						.Where(b => batchIds.Contains(b.StockBatchId))
						.ToDictionaryAsync(b => b.StockBatchId);

					int remaining = changeQty;
					foreach (var sold in soldByBatch)
					{
						if (remaining <= 0) break;
						returnedByBatch.TryGetValue(sold.BatchId, out var alreadyReturned);
						var qty = Math.Min(remaining, sold.Qty - alreadyReturned);
						if (qty <= 0 || !batchMap.TryGetValue(sold.BatchId, out var batch)) continue;

						AddToBatch(batch, sku, qty, reviserId, "Return", remark, orderItemId, result);
						remaining -= qty;
					}

					if (remaining > 0)
						return "原出庫批號已不存在，無法退回";

					result.ReturnedToOriginal = changeQty;
				}

				result.AdjustedQty = changeQty;
				result.TotalStock = sku.StockQty;
				result.PredictedQty = sku.StockQty;
				return null;
			});
		}

		/// <summary>
		/// 建立新批號並入庫（採購入庫、手動調整增加、匯入）。
		/// 批號建立與入庫在同一個交易內，失敗時不留下空批號；批號流水號在交易內加鎖取號。
		/// </summary>
		public async Task<StockAdjustResultDto> StockInNewBatchAsync(
			int skuId,
			int changeQty,
			string movementType,  // "Purchase" 或 "Adjust"
			DateTime? manufactureDate,
			int reviserId,
			string remark)
		{
			var result = new StockAdjustResultDto { SkuId = skuId };

			if (movementType != "Purchase" && movementType != "Adjust")
				return Fail(result, "只有採購入庫與手動調整可以建立新批號");
			var error = ValidateCommon(changeQty, true, movementType, reviserId, remark);
			if (error != null)
				return Fail(result, error);
			if (manufactureDate.HasValue && manufactureDate.Value.Date > TaiwanTime.Today)
				return Fail(result, "製造日期不可晚於今天");

			return await RunInTransactionAsync(result, async () =>
			{
				var sku = await LoadLockedSkuAsync(skuId);
				if (sku == null || !sku.IsActive)
					return "找不到 SKU 或 SKU 已停用";

				var capacityError = CheckCapacity(sku, changeQty);
				if (capacityError != null)
					return capacityError;

				var batch = new SupStockBatch
				{
					SkuId = sku.SkuId,
					Qty = 0,
					ManufactureDate = manufactureDate,
					ExpireDate = manufactureDate.HasValue && sku.ShelfLifeDays > 0
						? manufactureDate.Value.AddDays(sku.ShelfLifeDays)
						: null,
					Creator = reviserId,
					CreatedDate = DateTime.Now,
					BatchNumber = await NextBatchNumberAsync(sku.Product?.Brand?.BrandCode)
				};
				_context.SupStockBatches.Add(batch);

				AddToBatch(batch, sku, changeQty, reviserId, movementType, remark?.Trim() ?? string.Empty, null, result);

				result.NewBatchNumber = batch.BatchNumber;
				result.AdjustedQty = changeQty;
				result.TotalStock = sku.StockQty;
				result.PredictedQty = sku.StockQty;
				return null;
			});
		}


		/// <summary>
		/// 調整指定批號（手動調整）：增加或減少都只動這個批號。
		/// 減少時批號與 SKU 庫存都要夠；增加時不可超過最大庫存。
		/// </summary>
		public async Task<StockAdjustResultDto> AdjustBatchAsync(
			int batchId,
			int changeQty,
			bool isAdd,
			int reviserId,
			string remark)
		{
			var result = new StockAdjustResultDto();

			var error = ValidateCommon(changeQty, isAdd, "Adjust", reviserId, remark);
			if (error != null)
				return Fail(result, error);

			var skuId = await _context.SupStockBatches.AsNoTracking()
				.Where(b => b.StockBatchId == batchId)
				.Select(b => (int?)b.SkuId)
				.FirstOrDefaultAsync();
			if (skuId == null)
				return Fail(result, "找不到批號");
			result.SkuId = skuId.Value;

			return await RunInTransactionAsync(result, async () =>
			{
				var sku = await LoadLockedSkuAsync(skuId.Value);
				if (sku == null)
					return "找不到 SKU 資料";

				var batch = await _context.SupStockBatches.FirstOrDefaultAsync(b => b.StockBatchId == batchId);
				if (batch == null || batch.SkuId != sku.SkuId)
					return "找不到批號";
				await _context.Entry(batch).ReloadAsync();

				remark = remark?.Trim() ?? string.Empty;

				if (isAdd)
				{
					var capacityError = CheckCapacity(sku, changeQty);
					if (capacityError != null)
						return capacityError;
					AddToBatch(batch, sku, changeQty, reviserId, "Adjust", remark, null, result);
				}
				else
				{
					if (batch.Qty < changeQty)
						return $"批號庫存不足，最多可減少 {batch.Qty}";
					if (sku.StockQty < changeQty)
						return $"SKU 庫存不足，最多可減少 {sku.StockQty}";
					DeductFifo(new List<SupStockBatch> { batch }, sku, changeQty, reviserId, "Adjust", remark, null, result);
				}

				result.AdjustedQty = changeQty;
				result.TotalStock = sku.StockQty;
				result.PredictedQty = sku.StockQty;
				return null;
			});
		}


		#region 🔹 Private Helper Methods

		private static string? ValidateCommon(int changeQty, bool isAdd, string movementType, int reviserId, string? remark)
		{
			if (changeQty <= 0)
				return "異動數量必須大於 0";
			if (string.IsNullOrWhiteSpace(movementType) || !(isAdd ? AddTypes : DeductTypes).Contains(movementType))
				return "異動類型與增減方向不符";
			if (reviserId <= 0)
				return "找不到異動人員";
			if (remark != null && remark.Length > MaxRemarkLength)
				return $"備註最多 {MaxRemarkLength} 字";
			return null;
		}

		// 最大庫存量 0 表示不限制
		private static string? CheckCapacity(ProdProductSku sku, int addQty)
		{
			if (sku.MaxStockQty <= 0)
				return null;
			var room = sku.MaxStockQty - sku.StockQty;
			if (addQty > room)
				return room <= 0
					? $"已達最大庫存 {sku.MaxStockQty}，無法再增加"
					: $"超過最大庫存 {sku.MaxStockQty}，最多還能增加 {room}";
			return null;
		}

		// 在交易內執行；呼叫端已開交易就沿用，否則自己開、自己提交或回滾。
		// body 回傳 null 表示成功，回傳字串表示失敗原因（失敗時不存檔）。
		private async Task<StockAdjustResultDto> RunInTransactionAsync(StockAdjustResultDto result, Func<Task<string?>> body)
		{
			var ownTx = _context.Database.CurrentTransaction == null
				? await _context.Database.BeginTransactionAsync()
				: null;
			try
			{
				var error = await body();
				if (error != null)
				{
					if (ownTx != null)
					{
						await ownTx.RollbackAsync();
						_context.ChangeTracker.Clear();
					}
					result.BatchMovements.Clear();
					_pendingMovements.Clear();
					return Fail(result, error);
				}

				await _context.SaveChangesAsync();
				foreach (var (movement, batch) in _pendingMovements)
					movement.StockBatchId = batch.StockBatchId;
				_pendingMovements.Clear();
				if (ownTx != null)
					await ownTx.CommitAsync();

				result.Success = true;
				result.Message = "庫存異動成功";
				return result;
			}
			catch
			{
				_pendingMovements.Clear();
				if (ownTx != null)
				{
					await ownTx.RollbackAsync();
					_context.ChangeTracker.Clear();
				}
				throw;
			}
			finally
			{
				if (ownTx != null)
					await ownTx.DisposeAsync();
			}
		}

		// 先鎖住 SKU 列（同一 SKU 的異動排隊執行），再讀最新資料
		private async Task<ProdProductSku?> LoadLockedSkuAsync(int skuId)
		{
			await _context.Database.ExecuteSqlInterpolatedAsync(
				$"SELECT SkuId FROM PROD_ProductSku WITH (UPDLOCK, HOLDLOCK) WHERE SkuId = {skuId}");

			var sku = await _context.ProdProductSkus
				.Include(s => s.Product).ThenInclude(p => p.Brand)
				.FirstOrDefaultAsync(s => s.SkuId == skuId);
			if (sku != null)
				await _context.Entry(sku).ReloadAsync(); // 呼叫端可能已讀過（追蹤中的舊值），以鎖住後的資料為準
			return sku;
		}

		private async Task<List<SupStockBatch>> LoadFifoBatchesAsync(int skuId)
		{
			// 這次請求先前已讀過（追蹤中）的批號要重新讀，其餘查詢結果就是鎖住後的最新值
			var trackedIds = _context.ChangeTracker.Entries<SupStockBatch>()
				.Where(e => e.Entity.SkuId == skuId)
				.Select(e => e.Entity.StockBatchId)
				.ToHashSet();

			var batches = await _context.SupStockBatches
				.Where(b => b.SkuId == skuId && b.Qty > 0)
				.OrderBy(b => b.ExpireDate ?? DateTime.MaxValue)
				.ThenBy(b => b.CreatedDate)
				.ThenBy(b => b.StockBatchId)
				.ToListAsync();
			foreach (var b in batches.Where(b => trackedIds.Contains(b.StockBatchId)))
				await _context.Entry(b).ReloadAsync();
			return batches.Where(b => b.Qty > 0).ToList();
		}

		// 批號：{品牌代碼}{yyyyMMdd}-{當日流水號}，流水號全品牌共用。
		// 用應用程式鎖讓同時新增的請求依序取號（鎖在交易結束時釋放）。
		private async Task<string> NextBatchNumberAsync(string? brandCode)
		{
			await _context.Database.ExecuteSqlRawAsync(
				"EXEC sp_getapplock @Resource = 'SUP_StockBatchNumber', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000");

			var today = TaiwanTime.Today;
			var datePart = today.ToString("yyyyMMdd");
			var todayNumbers = await _context.SupStockBatches
				.Where(sb => sb.CreatedDate >= today && sb.CreatedDate < today.AddDays(1))
				.Select(sb => sb.BatchNumber)
				.ToListAsync();

			int maxSeq = 0;
			foreach (var bn in todayNumbers)
			{
				var seqStr = bn.Split('-').Last();
				if (int.TryParse(seqStr, out int seqNum))
					maxSeq = Math.Max(maxSeq, seqNum);
			}

			var code = string.IsNullOrWhiteSpace(brandCode) ? "XX" : brandCode.Trim();
			return $"{code}{datePart}-{maxSeq + 1:000}";
		}

		/// 入庫到指定批號：更新 batch + sku，寫歷史，填 BatchMovements
		private void AddToBatch(
			SupStockBatch batch,
			ProdProductSku sku,
			int addQty,
			int reviserId,
			string movementType,
			string remark,
			int? orderItemId,
			StockAdjustResultDto result)
		{
			int before = batch.Qty;
			batch.Qty += addQty;
			batch.Reviser = reviserId;
			batch.RevisedDate = DateTime.Now;

			sku.StockQty += addQty;

			AddHistory(batch, sku, movementType, addQty, true, before, reviserId, remark, orderItemId, result);
		}

		/// FIFO 扣庫（呼叫前已確認數量足夠）：更新多批號，寫歷史，填 BatchMovements
		private void DeductFifo(
			List<SupStockBatch> batches,
			ProdProductSku sku,
			int deductQty,
			int reviserId,
			string movementType,
			string remark,
			int? orderItemId,
			StockAdjustResultDto result)
		{
			int remaining = deductQty;

			foreach (var batch in batches)
			{
				if (remaining <= 0) break;

				int qty = Math.Min(batch.Qty, remaining);
				int before = batch.Qty;

				batch.Qty -= qty;
				batch.Reviser = reviserId;
				batch.RevisedDate = DateTime.Now;

				sku.StockQty -= qty;

				AddHistory(batch, sku, movementType, qty, false, before, reviserId, remark, orderItemId, result);
				remaining -= qty;
			}

			result.RemainingQty = remaining;
		}

		// 異動紀錄的 ChangeQty 一律存正數，增減方向看 BeforeQty → AfterQty
		private void AddHistory(
			SupStockBatch batch,
			ProdProductSku sku,
			string movementType,
			int qty,
			bool isAdd,
			int before,
			int reviserId,
			string remark,
			int? orderItemId,
			StockAdjustResultDto result)
		{
			_context.SupStockHistories.Add(new SupStockHistory
			{
				StockBatch = batch,
				ChangeType = movementType,
				ChangeQty = qty,
				BeforeQty = before,
				AfterQty = batch.Qty,
				Reviser = reviserId,
				RevisedDate = DateTime.Now,
				Remark = remark,
				OrderItemId = orderItemId
			});

			var movement = new SupStockMovementDto
			{
				SkuId = sku.SkuId,
				StockBatchId = batch.StockBatchId,
				MovementType = movementType,
				ChangeQty = qty,
				IsAdd = isAdd,
				CurrentQty = before,
				AfterQty = batch.Qty,
				SkuCode = sku.SkuCode,
				ProductName = sku.Product?.ProductName,
				BrandName = sku.Product?.Brand?.BrandName,
				BatchNumber = batch.BatchNumber,
				PredictedQty = sku.StockQty,
				Remark = remark
			};
			result.BatchMovements.Add(movement);
			_pendingMovements.Add((movement, batch)); // 新批號存檔後才有 ID
		}

		#endregion

		// 回傳失敗
		private static StockAdjustResultDto Fail(StockAdjustResultDto result, string message)
		{
			result.Success = false;
			result.Message = message;
			return result;
		}

	}
}
