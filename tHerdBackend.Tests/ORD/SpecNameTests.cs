using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.DTOs.PROD.ORD;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.ORD
{
	/// <summary>購物車、訂單與退換貨顯示客人看得懂的規格名稱；頁首件數和購物車頁一致</summary>
	[Collection(DatabaseCollection.Name)]
	public class SpecNameTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Fact]
		public async Task 購物車顯示規格名稱而不是內部代碼()
		{
			var member = await _data.MemberAsync();
			var named = await SkuAsync(("口味", 2, "巧克力"), ("容量", 1, "30 單位"));
			var unnamed = await SkuAsync();
			await AddAsync(member, named.SkuId);
			await AddAsync(member, unnamed.SkuId);

			await using var scope = database.NewScope();
			var cart = await scope.Get<ICartService>().GetAsync(member, null, null);

			Assert.Equal(["30 單位 / 巧克力", ""], cart.Items.Select(i => i.SkuName));
		}

		[Fact]
		public async Task 訂單與退換貨顯示規格名稱()
		{
			var member = await _data.MemberAsync();
			var sku = await SkuAsync(("容量", 1, "30 單位"));
			var order = await _data.OrderAsync(member, (sku.SkuId, 2), change: o =>
				(o.PaymentStatus, o.OrderStatusId, o.ShippingStatusId, o.DeliveredDate) = (PaymentStatuses.Paid, OrderStatuses.Completed, ShippingStatuses.Delivered, TaiwanTime.Today));

			await using var scope = database.NewScope();
			var orders = scope.Get<IMemberOrderService>();
			Assert.Equal("30 單位", Assert.Single((await orders.GetOrderAsync(member, order.OrderId)).Items).SpecName);

			var form = await orders.GetReturnFormAsync(member, order.OrderId);
			var item = Assert.Single(form.Items);
			Assert.Equal(("30 單位", 2, 2), (item.SpecName, item.Qty, item.MaxQty));

			await orders.CreateReturnAsync(member, new ReturnCreateDto
			{
				OrderId = order.OrderId,
				Type = form.Types[0].Value,
				ReasonCode = form.Reasons[0].Value,
				Scope = ReturnCodes.ScopeItems,
				Items = [new ReturnCreateItemDto { OrderItemId = item.OrderItemId, Qty = 1 }]
			});
			var request = Assert.Single((await orders.GetReturnsAsync(member, order.OrderId, 1)).Items);
			Assert.Equal("30 單位", Assert.Single(request.Items).SpecName);
		}

		[Fact]
		public async Task 沒有規格的舊項目不算件數()
		{
			var member = await _data.MemberAsync();
			var sku = await SkuAsync();
			var old = await SkuAsync();
			await AddAsync(member, sku.SkuId, 2);
			await using var scope = database.NewScope();
			var cart = scope.Db.OrdShoppingCarts.Single(c => c.UserNumberId == member);
			scope.Db.OrdShoppingCartItems.Add(new OrdShoppingCartItem { CartId = cart.CartId, ProductId = old.ProductId, SkuId = null, Qty = 3, CreatedDate = TaiwanTime.Now });
			await scope.Db.SaveChangesAsync();

			Assert.Equal(2, await scope.Get<IShoppingCartRepository>().CountAsync(member, null));
		}

		private async Task AddAsync(int member, int skuId, int qty = 1)
		{
			await using var scope = database.NewScope();
			await scope.Get<IShoppingCartRepository>().AddAsync(new AddToCartDto { SkuId = skuId, Qty = qty }, member);
		}

		/// <summary>有庫存的規格，specs 是規格群組、群組順序與選項名稱</summary>
		private Task<ProdProductSku> SkuAsync(params (string Group, int OrderSeq, string Option)[] specs)
			=> _data.StockedSkuAsync(change: sku => sku.SpecificationOptions = specs.Select(s => new ProdSpecificationOption
			{
				OptionName = s.Option,
				OrderSeq = 1,
				SpecificationConfig = new ProdSpecificationConfig { Product = sku.Product, GroupName = s.Group, OrderSeq = s.OrderSeq }
			}).ToList());
	}
}
