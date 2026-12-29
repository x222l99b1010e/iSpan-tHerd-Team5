using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.DTOs.PROD.ord;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Services.ORD;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.ORD
{
	/// <summary>購物車的數量、訪客購物車的合併與結帳</summary>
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

		[Fact]
		public async Task 登入後訪客購物車併進會員的而且同一商品最多99件()
		{
			var member = await _data.MemberAsync();
			var (both, guestOnly) = (await _data.StockedSkuAsync(qty: 200), await _data.StockedSkuAsync());
			var guest = Guid.NewGuid().ToString();
			await AddSkuAsync(both.SkuId, 60, member);
			await AddSkuAsync(both.SkuId, 60, null, guest);
			await AddSkuAsync(guestOnly.SkuId, 2, null, guest);

			await using var scope = database.NewScope();
			await scope.Get<IShoppingCartRepository>().MergeGuestCartAsync(guest, member);

			var quantities = (await CartAsync(member)).Items.ToDictionary(i => i.SkuId, i => i.Quantity);
			Assert.Equal((99, 2), (quantities[both.SkuId], quantities[guestOnly.SkuId]));
			Assert.False(await scope.Db.OrdShoppingCarts.AnyAsync(c => c.SessionId == guest));
		}

		[Fact]
		public async Task 同時加入同一個商品數量不會少算()
		{
			const int times = 5;
			var member = await _data.MemberAsync();
			var sku = await _data.StockedSkuAsync();

			Assert.Equal(times, await Concurrently.RunAsync(database, times, (scope, _) =>
				scope.Get<IShoppingCartRepository>().AddAsync(new AddToCartDto { SkuId = sku.SkuId, Qty = 1 }, member)));

			Assert.Equal(times, Assert.Single((await CartAsync(member)).Items).Quantity);
		}

		[Fact]
		public async Task 結帳連按兩次只成立一張訂單()
		{
			var (member, logistics) = (await _data.MemberAsync(), await _data.LogisticsAsync());
			var sku = await _data.StockedSkuAsync();
			await AddSkuAsync(sku.SkuId, 2, member);

			var succeeded = await Concurrently.RunAsync(database, 2, (scope, _) => CheckoutAsync(scope, member, logistics, new OrderItemDto { SkuId = sku.SkuId, Quantity = 2 }));

			Assert.Equal((1, 1), (succeeded, await _data.OrderCountAsync(member)));
			Assert.Empty((await CartAsync(member)).Items);
		}

		[Theory]
		[InlineData(3)]
		[InlineData(null)]
		public async Task 購物車和畫面不同時不成立訂單(int? seenQty)
		{
			var (member, logistics) = (await _data.MemberAsync(), await _data.LogisticsAsync());
			var sku = await _data.StockedSkuAsync();
			await AddSkuAsync(sku.SkuId, 2, member);
			await using var scope = database.NewScope();

			var error = await Assert.ThrowsAsync<UserFacingException>(() => CheckoutAsync(scope, member, logistics, seenQty is { } qty ? new OrderItemDto { SkuId = sku.SkuId, Quantity = qty } : null!));

			Assert.Contains("有變動", error.Message);
			Assert.Equal(0, await _data.OrderCountAsync(member));
		}

		private static Task<CheckoutResultDto> CheckoutAsync(TestScope scope, int member, int logistics, OrderItemDto item)
		{
			var shipping = new ShippingOptionsService(scope.Db, Options.Create(new OrderSettings { CheckoutLogisticsIds = logistics.ToString() }));
			return new CartService(scope.Db, scope.Get<IOrderCalculationService>(), scope.Get<OrderPlacer>(), scope.Get<IECPayService>(), shipping).CheckoutAsync(member, new CheckoutRequest
			{
				CartItems = [item],
				ReceiverName = "測試收件人",
				ReceiverPhone = "0900000000",
				ReceiverAddress = "測試地址",
				LogisticsId = logistics
			});
		}

		private async Task AddSkuAsync(int skuId, int qty, int? member, string? sessionId = null)
		{
			await using var scope = database.NewScope();
			await scope.Get<IShoppingCartRepository>().AddAsync(new AddToCartDto { SkuId = skuId, Qty = qty, SessionId = sessionId }, member);
		}

		/// <summary>放一個庫存 10 件、售價 100 元的商品，回傳購物車項目的編號</summary>
		private async Task<int> AddAsync(int member, int qty, decimal? listPrice = null)
		{
			var sku = await _data.StockedSkuAsync(change: s => s.ListPrice = listPrice ?? s.ListPrice);
			await AddSkuAsync(sku.SkuId, qty, member);
			return (await CartAsync(member)).Items.Single(i => i.SkuId == sku.SkuId).CartItemId;
		}

		private async Task UpdateAsync(int member, int item, int qty)
		{
			await using var scope = database.NewScope();
			await scope.Get<ICartService>().UpdateQtyAsync(member, item, qty);
		}

		private async Task<CartDto> CartAsync(int member)
		{
			await using var scope = database.NewScope();
			return await scope.Get<ICartService>().GetAsync(member, null, null);
		}
	}
}
