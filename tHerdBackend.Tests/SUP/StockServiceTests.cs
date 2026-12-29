using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.SUP.Stock;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.SUP
{
	/// <summary>庫存異動：規格的庫存、批號的數量與異動紀錄要一致</summary>
	[Collection(DatabaseCollection.Name)]
	public class StockServiceTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Fact]
		public async Task 入庫會建立批號並記下前後數量()
		{
			var sku = await _data.SkuAsync();

			var batch = await _data.StockInAsync(sku.SkuId, 5);

			var stock = await _data.StockOfAsync(sku.SkuId);
			Assert.Equal((5, 5), (stock.Total, stock[batch]));
			await using var scope = database.NewScope();
			var history = await scope.Db.SupStockHistories.SingleAsync(h => h.StockBatch.SkuId == sku.SkuId);
			Assert.Equal((StockMovementTypes.Purchase, 5, 0, 5), (history.ChangeType, history.ChangeQty, history.BeforeQty, history.AfterQty));
		}

		[Fact]
		public async Task 不能入庫的情況()
		{
			var inactive = await _data.SkuAsync(change: s => s.IsActive = false);
			var full = await _data.SkuAsync(change: s => s.MaxStockQty = 4);
			var stoppedSupplier = await _data.SkuAsync(change: s => s.Product.Brand.Supplier.IsActive = false);

			foreach (var (sku, reason) in new[] { (inactive, "已停用，不能入庫"), (full, "最多只能再增加 4"), (stoppedSupplier, "已停用，不能採購入庫") })
			{
				var error = await Assert.ThrowsAsync<UserFacingException>(() => _data.StockInAsync(sku.SkuId, 5));

				Assert.Contains(reason, error.Message);
				Assert.Equal(0, (await _data.StockOfAsync(sku.SkuId)).Total);
			}
		}

		[Fact]
		public async Task 減少庫存時先到期的批號先扣()
		{
			var sku = await _data.SkuAsync();
			var noExpiry = await _data.StockInAsync(sku.SkuId, 3);
			var late = await _data.StockInAsync(sku.SkuId, 3, expireInDays: 20);
			var early = await _data.StockInAsync(sku.SkuId, 3, expireInDays: 10);

			await RunAsync(s => s.DecreaseAsync(sku.SkuId, 4, TestData.StaffId, null));

			var stock = await _data.StockOfAsync(sku.SkuId);
			Assert.Equal((5, 0, 2, 3), (stock.Total, stock[early], stock[late], stock[noExpiry]));
		}

		[Fact]
		public async Task 庫存不夠時一件都不扣()
		{
			var sku = await _data.StockedSkuAsync(qty: 3);

			await Assert.ThrowsAsync<StockShortageException>(() => RunAsync(s => s.DecreaseAsync(sku.SkuId, 4, TestData.StaffId, null)));

			var stock = await _data.StockOfAsync(sku.SkuId);
			Assert.Equal((3, 3), (stock.Total, stock.Batches.Values.Sum()));
		}

		[Fact]
		public async Task 銷售不會賣出過期的批號()
		{
			var (sku, item) = await SoldAsync(expireInDays: 10);
			var expired = await _data.StockInAsync(sku, 5, expireInDays: -1);

			await RunAsync(s => s.SellAsync([new(item, sku, 2)], TestData.StaffId, null));
			var error = await Assert.ThrowsAsync<StockShortageException>(() => RunAsync(s => s.SellAsync([new(item, sku, 6)], TestData.StaffId, null)));

			Assert.Contains("另有 5 件已過期", error.Message);
			Assert.Equal(sku, error.SkuId);
			Assert.Equal(5, (await _data.StockOfAsync(sku))[expired]);
		}

		[Fact]
		public async Task 退貨加回當初出貨的批號()
		{
			var (sku, item) = await SoldAsync(expireInDays: 10);
			var other = await _data.StockInAsync(sku, 5, expireInDays: 5);

			await RunAsync(s => s.ReturnAsync([new(item, sku, 3)], TestData.StaffId, null));

			var stock = await _data.StockOfAsync(sku);
			Assert.Equal((15, 5), (stock.Total, stock[other]));
			Assert.Equal(10, stock.Batches.Single(b => b.Key != other).Value);
		}

		[Fact]
		public async Task 出貨的批號過期後不能退貨入庫但取消訂單可以()
		{
			var (sku, item) = await SoldAsync(expireInDays: 10);
			await using (var scope = database.NewScope())
				await scope.Db.SupStockBatches.Where(b => b.SkuId == sku).ExecuteUpdateAsync(set => set.SetProperty(b => b.ExpireDate, TaiwanTime.Today.AddDays(-1)));

			await Assert.ThrowsAsync<UserFacingException>(() => RunAsync(s => s.ReturnAsync([new(item, sku, 3)], TestData.StaffId, null)));
			Assert.Equal(7, (await _data.StockOfAsync(sku)).Total);

			await RunAsync(s => s.RestoreUnshippedAsync([new(item, sku, 3)], TestData.StaffId, null));
			Assert.Equal(10, (await _data.StockOfAsync(sku)).Total);
		}

		[Fact]
		public async Task 一次出庫多項時有一項不夠就全部不扣()
		{
			var (enough, first) = await SoldAsync(expireInDays: 10);
			var (few, second) = await SoldAsync(expireInDays: 10);

			var error = await Assert.ThrowsAsync<StockShortageException>(() => RunAsync(s => s.SellAsync([new(first, enough, 1), new(second, few, 8)], TestData.StaffId, null)));
			Assert.Equal(few, error.SkuId);
			Assert.Equal((7, 7), ((await _data.StockOfAsync(enough)).Total, (await _data.StockOfAsync(few)).Total));

			await RunAsync(s => s.SellAsync([new(first, enough, 1), new(first, enough, 2), new(second, few, 7)], TestData.StaffId, null));
			Assert.Equal((4, 0), ((await _data.StockOfAsync(enough)).Total, (await _data.StockOfAsync(few)).Total));
		}

		[Fact]
		public async Task 同時出庫的項目順序相反也不會互等()
		{
			var (a, itemA) = await SoldAsync(expireInDays: 10);
			var (b, itemB) = await SoldAsync(expireInDays: 10);
			OrderStockLine[] lines = [new(itemA, a, 1), new(itemB, b, 1)];
			OrderStockLine[] reversed = [.. lines.Reverse()];

			var succeeded = await Concurrently.RunAsync(database, 7, (scope, i) => scope.Get<IStockService>().SellAsync(i % 2 == 0 ? lines : reversed, TestData.StaffId, null));

			Assert.Equal(7, succeeded);
			Assert.Equal((0, 0), ((await _data.StockOfAsync(a)).Total, (await _data.StockOfAsync(b)).Total));
		}

		[Theory]
		[InlineData(StockActions.Increase, 2, 10, 12)]
		[InlineData(StockActions.Decrease, 2, 10, 8)]
		[InlineData(StockActions.Expire, 2, -1, 8)]
		public async Task 調整一個批號(string operation, int qty, int expireInDays, int expected)
		{
			var sku = await _data.StockedSkuAsync(qty: 10, expireInDays: expireInDays);

			await ChangeBatchAsync(sku.SkuId, operation, qty);

			var stock = await _data.StockOfAsync(sku.SkuId);
			Assert.Equal((expected, expected), (stock.Total, stock.Batches.Values.Single()));
		}

		[Theory]
		[InlineData(StockActions.Decrease, 11)]
		[InlineData(StockActions.Expire, 1)]
		public async Task 批號減少過多或還沒過期就報廢會被擋下(string operation, int qty)
		{
			var sku = await _data.StockedSkuAsync(qty: 10, expireInDays: 10);

			await Assert.ThrowsAsync<UserFacingException>(() => ChangeBatchAsync(sku.SkuId, operation, qty));

			Assert.Equal(10, (await _data.StockOfAsync(sku.SkuId)).Total);
		}

		[Fact]
		public async Task 匯入時有一列錯誤就全部不匯入()
		{
			var sku = await _data.SkuAsync();
			List<StockImportRowDto> rows =
			[
				new() { Row = 2, SkuCode = sku.SkuCode, Qty = 5 },
				new() { Row = 3, SkuCode = "NOT-EXIST", Qty = 5 },
				new() { Row = 4, SkuCode = sku.SkuCode, Qty = 5, ExpireDate = TaiwanTime.Today.AddDays(-1) }
			];

			var error = await Assert.ThrowsAsync<UserFacingException>(() => RunAsync(s => s.ImportAsync(rows, TestData.StaffId)));

			Assert.Contains("第 3 列", error.Message);
			Assert.Contains("第 4 列", error.Message);
			Assert.Equal(0, (await _data.StockOfAsync(sku.SkuId)).Total);

			await RunAsync(s => s.ImportAsync(rows.Take(1).ToList(), TestData.StaffId));
			Assert.Equal(5, (await _data.StockOfAsync(sku.SkuId)).Total);
		}

		[Fact]
		public async Task 匯入每一列各建立一個批號並檢查加總後的最大庫存()
		{
			var sku = await _data.SkuAsync(change: s => s.MaxStockQty = 10);
			var other = await _data.SkuAsync();
			StockImportRowDto Row(int row, string code, int qty) => new() { Row = row, SkuCode = code, Qty = qty };

			var error = await Assert.ThrowsAsync<UserFacingException>(() => RunAsync(s => s.ImportAsync([Row(2, sku.SkuCode, 6), Row(3, sku.SkuCode, 6)], TestData.StaffId)));
			Assert.Contains("第 3 列", error.Message);
			Assert.DoesNotContain("第 2 列", error.Message);

			await RunAsync(s => s.ImportAsync([Row(2, other.SkuCode, 1), Row(3, sku.SkuCode.ToLowerInvariant(), 6), Row(4, sku.SkuCode, 4)], TestData.StaffId));

			var stock = await _data.StockOfAsync(sku.SkuId);
			Assert.Equal(10, stock.Total);
			Assert.Equal([4, 6], stock.Batches.Values.Order());
			Assert.Equal(1, (await _data.StockOfAsync(other.SkuId)).Total);
			await using var scope = database.NewScope();
			Assert.Equal(2, await scope.Db.SupStockHistories.CountAsync(h => h.StockBatch.SkuId == sku.SkuId));
		}

		[Fact]
		public async Task 同時減少庫存不會變成負數()
		{
			var sku = await _data.StockedSkuAsync(qty: 5);

			var succeeded = await Concurrently.RunAsync(database, 10, (scope, _) => scope.Get<IStockService>().DecreaseAsync(sku.SkuId, 1, TestData.StaffId, null));

			Assert.Equal(5, succeeded);
			var stock = await _data.StockOfAsync(sku.SkuId);
			Assert.Equal((0, 0), (stock.Total, stock.Batches.Values.Sum()));
		}

		[Fact]
		public async Task 同時入庫的批號不會重複()
		{
			const int count = 8;
			var sku = await _data.SkuAsync();

			await Concurrently.RunAsync(database, count, (scope, _) => scope.Get<IStockService>().StockInAsync(new StockInDto { SkuId = sku.SkuId, Qty = 1 }, TestData.StaffId));

			var stock = await _data.StockOfAsync(sku.SkuId);
			Assert.Equal((count, count), (stock.Total, stock.Batches.Count));
		}

		/// <summary>入庫 10 件、賣出 3 件的規格與訂單明細</summary>
		private async Task<(int SkuId, int OrderItemId)> SoldAsync(int expireInDays)
		{
			var sku = await _data.StockedSkuAsync(qty: 10, expireInDays: expireInDays);
			var order = await _data.OrderAsync(await _data.MemberAsync(), (sku.SkuId, 3));
			await using var scope = database.NewScope();
			return (sku.SkuId, await scope.Db.OrdOrderItems.Where(i => i.OrderId == order.OrderId).Select(i => i.OrderItemId).SingleAsync());
		}

		private async Task ChangeBatchAsync(int skuId, string operation, int qty)
		{
			await using var scope = database.NewScope();
			var batchId = await scope.Db.SupStockBatches.Where(b => b.SkuId == skuId).Select(b => b.StockBatchId).SingleAsync();
			await scope.Get<IStockService>().ChangeBatchAsync(new StockBatchMoveDto { StockBatchId = batchId, Operation = operation, Qty = qty }, TestData.StaffId);
		}

		private async Task RunAsync(Func<IStockService, Task> work)
		{
			await using var scope = database.NewScope();
			await work(scope.Get<IStockService>());
		}
	}
}
