using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Infra.Models;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.PROD
{
	/// <summary>後台存商品時，同一個商品有庫存異動</summary>
	[Collection(DatabaseCollection.Name)]
	public class ProductSaveTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public async Task 存商品和庫存異動同時進行不會互相卡住(bool isStockIn)
		{
			var sku = await _data.StockedSkuAsync(qty: 10, change: s => (s.CostPrice, s.ListPrice) = (50, 120));
			var order = await _data.OrderAsync(await _data.MemberAsync(), (sku.SkuId, 1));
			var typeId = await TypeAsync();

			Task save, move;
			// 讓存檔鎖住商品之後，停在寫入分類那一步
			await using (await Concurrently.LockAsync(database, $"UPDATE PROD_ProductTypeConfig SET OrderSeq = OrderSeq + 1 WHERE ProductTypeId = {typeId}"))
			{
				save = Task.Run(() => SaveAsync(sku.ProductId, typeId));
				await Concurrently.WaitForBlockedAsync(database, 1, save);
				move = Task.Run(() => isStockIn ? _data.StockInAsync(sku.SkuId, 5) : CancelAsync(order));
				await Concurrently.WaitForBlockedAsync(database, 2, save, move);
			}
			await Task.WhenAll(save, move);

			var stock = await _data.StockOfAsync(sku.SkuId);
			Assert.Equal(isStockIn ? (14, 14) : (10, 10), (stock.Total, stock.Batches.Values.Sum()));
		}

		[Fact]
		public async Task 最大庫存量填0表示不限制()
		{
			var sku = await SellableAsync();
			var typeId = await TypeAsync();

			Assert.Empty(await TrySaveAsync(sku.ProductId, typeId, f => (f.Skus[0].ReorderPoint, f.Skus[0].MaxStockQty) = (5, 0)));
			var errors = await TrySaveAsync(sku.ProductId, typeId, f => (f.Skus[0].ReorderPoint, f.Skus[0].MaxStockQty) = (5, 4));
			Assert.Equal("最大庫存量不可低於再訂購點", Assert.Single(errors).Message);
		}

		[Fact]
		public async Task 新加的商品圖片要前台顯示得出來_原本掛著的不擋()
		{
			var sku = await SellableAsync();
			var typeId = await TypeAsync();
			var image = await _data.ImageAsync("PROD");
			var localOnly = await _data.ImageAsync("PROD", f => f.FileUrl = "/uploads/a.png");

			var errors = await TrySaveAsync(sku.ProductId, typeId, f => f.ImageIds = [localOnly.FileId]);
			Assert.Equal(nameof(ProductEditDto.ImageIds), Assert.Single(errors).Field);

			Assert.Empty(await TrySaveAsync(sku.ProductId, typeId, f => f.ImageIds = [image.FileId]));
			await using (var scope = database.NewScope())
				await scope.Db.SysAssetFiles.Where(f => f.FileId == image.FileId).ExecuteUpdateAsync(set => set.SetProperty(f => f.IsActive, false));
			Assert.Empty(await TrySaveAsync(sku.ProductId, typeId, f => Assert.Equal([image.FileId], f.ImageIds)));
		}

		private Task<ProdProductSku> SellableAsync() => _data.StockedSkuAsync(qty: 10, change: s => (s.CostPrice, s.ListPrice) = (50, 120));

		private async Task<int> TypeAsync()
		{
			await using var scope = database.NewScope();
			var type = new ProdProductTypeConfig { ProductTypeCode = Guid.NewGuid().ToString("N")[..10], ProductTypeName = "測試分類", IsActive = true };
			scope.Db.ProdProductTypeConfigs.Add(type);
			await scope.Db.SaveChangesAsync();
			return type.ProductTypeId;
		}

		private async Task SaveAsync(int productId, int typeId) => Assert.Empty(await TrySaveAsync(productId, typeId));

		/// <summary>打開編輯表單改掉幾欄再存檔，回傳欄位錯誤</summary>
		private async Task<List<FieldError>> TrySaveAsync(int productId, int typeId, Action<ProductEditDto>? change = null)
		{
			await using var scope = database.NewScope();
			scope.Get<SignedInUser>().UserNumberId = TestData.StaffId;
			var products = scope.Get<IProductService>();
			var form = (await products.GetForEditAsync(productId))!;
			(form.ShortDesc, form.FullDesc, form.VolumeCubicMeter, form.VolumeUnit) = ("簡述", "說明", 1, "cm");
			form.Types = [new ProductEditTypeDto { ProductTypeId = typeId, IsPrimary = true }];
			change?.Invoke(form);
			return await products.SaveAsync(form);
		}

		private async Task CancelAsync(OrdOrder order)
		{
			await using var scope = database.NewScope();
			await scope.Get<IOrderAdminService>().ChangeStatusAsync(new OrderStatusChangeDto
			{
				OrderId = order.OrderId, Field = OrderStatusField.Order, From = order.OrderStatusId, To = OrderStatuses.Cancelled
			}, TestData.StaffId);
		}
	}
}
