using tHerdBackend.Core.DTOs.PROD.ord;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.ORD
{
	/// <summary>購物車的數量與劃掉的原價</summary>
	[Collection(DatabaseCollection.Name)]
	public class CartTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Fact]
		public async Task 劃掉的原價和商品頁用同一個欄位()
		{
			var member = await _data.MemberAsync();
			await AddAsync(member, 2, listPrice: 149);

			var cart = await CartAsync(member);

			Assert.Equal((149, 100), (cart.Items[0].ListPrice, cart.Items[0].SalePrice));
			Assert.Equal(149 * 2, cart.Amount.ListTotal);
		}

		[Fact]
		public async Task 數量可以一次改到想要的件數()
		{
			var member = await _data.MemberAsync();
			var item = await AddAsync(member, 8);

			await UpdateAsync(member, item, 3);
			Assert.Equal(3, (await CartAsync(member)).Items[0].Quantity);

			Assert.Equal("庫存只剩 10 件", (await Assert.ThrowsAsync<UserFacingException>(() => UpdateAsync(member, item, 11))).Message);
			Assert.Equal(3, (await CartAsync(member)).Items[0].Quantity);
		}

		[Fact]
		public async Task 不能改別人的購物車()
		{
			var item = await AddAsync(await _data.MemberAsync(), 2);

			await Assert.ThrowsAsync<UserFacingException>(async () => await UpdateAsync(await _data.MemberAsync(), item, 1));
		}

		[Fact]
		public async Task 改數量時商品剛好被移除會說明原因()
		{
			const int rounds = 15;
			var member = await _data.MemberAsync();
			for (var i = 0; i < rounds; i++)
			{
				var item = await AddAsync(member, 8);
				var update = Record.ExceptionAsync(() => UpdateAsync(member, item, 3));
				await using (var scope = database.NewScope()) await scope.Get<ICartService>().RemoveAsync(member, item);

				if (await update is { } error) Assert.IsType<UserFacingException>(error);
			}
		}

		/// <summary>放一個庫存 10 件、售價 100 元的商品，回傳購物車項目的編號</summary>
		private async Task<int> AddAsync(int member, int qty, decimal? listPrice = null)
		{
			var sku = await _data.StockedSkuAsync(change: s => s.ListPrice = listPrice ?? s.ListPrice);
			await using (var scope = database.NewScope()) await scope.Get<IShoppingCartRepository>().AddAsync(new AddToCartDto { SkuId = sku.SkuId, Qty = qty }, member);
			return (await CartAsync(member)).Items.Single(i => i.SkuId == sku.SkuId).CartItemId;
		}

		private async Task UpdateAsync(int member, int item, int qty)
		{
			await using var scope = database.NewScope();
			await scope.Get<ICartService>().UpdateQtyAsync(member, item, qty);
		}

		private async Task<Core.DTOs.ORD.CartDto> CartAsync(int member)
		{
			await using var scope = database.NewScope();
			return await scope.Get<ICartService>().GetAsync(member, null, null);
		}
	}
}
