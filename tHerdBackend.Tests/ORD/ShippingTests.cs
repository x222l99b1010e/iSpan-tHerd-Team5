using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.ORD;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.ORD
{
	/// <summary>依總重算運費，以及不能寄的重量</summary>
	[Collection(DatabaseCollection.Name)]
	public class ShippingTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		#region 運費

		// 0～3 公斤 90 元、3.1～7 公斤停用、7.1～10 公斤 115 元、超過 10 公斤沒有設定
		[Theory]
		[InlineData(0, 90)]
		[InlineData(3, 90)]
		[InlineData(3.05, null)]
		[InlineData(5, null)]
		[InlineData(7, null)]
		[InlineData(7.05, 115)]
		[InlineData(10, 115)]
		[InlineData(10.01, null)]
		public async Task 落在停用的區間或超過上限就不能寄(double kilograms, int? expected)
		{
			var logistics = await StoppedInTheMiddleAsync();

			var (fee, error) = await FeeAsync(logistics, (decimal)kilograms);

			Assert.Equal(expected, error == null ? (int)fee : null);
			if (expected == null) Assert.Contains($"{kilograms:0.##} 公斤", error);
		}

		[Fact]
		public async Task 區間之間的空隙算在下一段()
		{
			var logistics = await _data.LogisticsAsync((0, 3, 90, true), (3.1m, null, 100, true));

			Assert.Equal((100, null), await FeeAsync(logistics, 3.05m));
		}

		#endregion

		#region 結帳

		[Theory]
		[InlineData(100)]
		[InlineData(2000)]
		public async Task 不能寄的重量不能結帳滿額免運也一樣(int price)
		{
			var member = await _data.MemberAsync();
			var sku = await HeavySkuAsync(price);

			await AssertCannotPlaceAsync(_data.Draft(member, await StoppedInTheMiddleAsync(), items: (sku.SkuId, 1)), "5 公斤");

			Assert.Equal(0, await _data.OrderCountAsync(member));
			Assert.Equal(10, (await _data.StockOfAsync(sku.SkuId)).Total);
		}

		[Fact]
		public async Task 物流商停用後滿額免運的訂單也不能用()
		{
			var sku = await _data.StockedSkuAsync(price: 2000);
			var logistics = await _data.LogisticsAsync();
			await using (var scope = database.NewScope())
				await scope.Get<ILogisticsAdminService>().SetActiveAsync(logistics, false, TestData.StaffId);

			await AssertCannotPlaceAsync(_data.Draft(await _data.MemberAsync(), logistics, items: (sku.SkuId, 1)), "目前不能使用");
		}

		#endregion

		#region 購物車

		[Fact]
		public async Task 購物車標出不能寄的物流並先選能寄的()
		{
			var (stopped, usable) = (await StoppedInTheMiddleAsync(), await _data.LogisticsAsync());
			var member = await MemberWithCartAsync(await HeavySkuAsync());

			var cart = await CartAsync(member, null, stopped, usable);

			Assert.Equal([(stopped, false), (usable, true)], cart.Logistics.Select(l => (l.LogisticsId, l.CanShip)));
			Assert.Equal((usable, null, TestData.ShippingFee), (cart.LogisticsId, cart.Amount.ShippingError, cart.Amount.ShippingFee));
		}

		[Fact]
		public async Task 後台沒開放前台結帳的物流商不列在購物車()
		{
			var (closed, open) = (await _data.LogisticsAsync(), await _data.LogisticsAsync());
			var member = await MemberWithCartAsync(await _data.StockedSkuAsync());

			var cart = await CartAsync(member, closed, open);

			Assert.Equal([open], cart.Logistics.Select(l => l.LogisticsId));
			Assert.Equal(open, cart.LogisticsId);
		}

		[Fact]
		public async Task 會員選過的物流不能寄時留著並說明原因()
		{
			var (stopped, usable) = (await StoppedInTheMiddleAsync(), await _data.LogisticsAsync());
			var member = await MemberWithCartAsync(await HeavySkuAsync());

			var cart = await CartAsync(member, stopped, stopped, usable);

			Assert.Equal(stopped, cart.LogisticsId);
			Assert.Contains("不能寄送", cart.Amount.ShippingError);
		}

		[Fact]
		public async Task 不能買的商品不算進購物車的重量()
		{
			var (stopped, usable) = (await StoppedInTheMiddleAsync(), await _data.LogisticsAsync());
			var member = await MemberWithCartAsync(await _data.SkuAsync(change: s => s.Product.Weight = 5000), await _data.StockedSkuAsync());

			var cart = await CartAsync(member, null, stopped, usable);

			Assert.Equal((stopped, 90), (cart.LogisticsId, cart.Amount.ShippingFee));
			Assert.All(cart.Logistics, l => Assert.True(l.CanShip));
		}

		#endregion

		#region 後台的影響說明

		[Fact]
		public async Task 停用或刪除區間前說明對訂單的影響()
		{
			var logistics = await _data.LogisticsAsync((0, 3, 90, true), (3, 7, 100, true), (7, 10, 115, false), (10, null, 130, true));

			await using var scope = database.NewScope();
			var rates = await scope.Get<ILogisticsAdminService>().GetRatesAsync(logistics);

			Assert.Equal("3～7 公斤的訂單不能選這家物流", rates[1].DisableEffect);
			Assert.Equal("3～7 公斤的訂單會改收 90 元（目前 100 元）", rates[1].DeleteEffect);
			Assert.Equal("7～10 公斤的訂單會改收 100 元", rates[2].DeleteEffect);
			// 接手的那一段也停用時，還是不能寄
			Assert.Equal("超過 10 公斤的訂單不能選這家物流", rates[3].DeleteEffect);
		}

		[Fact]
		public async Task 刪除區間後由相鄰的接手()
		{
			var logistics = await _data.LogisticsAsync((0, 3, 90, true), (3, 7, 100, true), (7, null, 115, true));
			await using var scope = database.NewScope();
			var middle = (await scope.Get<ILogisticsAdminService>().GetRatesAsync(logistics))[1];

			await scope.Get<ILogisticsAdminService>().DeleteRateAsync(middle.LogisticsRateId, TestData.StaffId);

			Assert.Equal((90, null), await FeeAsync(logistics, 5));
		}

		#endregion

		private Task<int> StoppedInTheMiddleAsync() => _data.LogisticsAsync((0, 3, 90, true), (3.1m, 7, 100, false), (7.1m, 10, 115, true));

		/// <summary>一件 5 公斤的商品</summary>
		private Task<ProdProductSku> HeavySkuAsync(decimal price = 100) => _data.StockedSkuAsync(price, change: s => s.Product.Weight = 5000);

		private async Task<(decimal Fee, string? Error)> FeeAsync(int logistics, decimal kilograms)
		{
			await using var scope = database.NewScope();
			return await scope.Get<ILogisticsRateService>().GetFeeAsync(kilograms, logistics);
		}

		private async Task AssertCannotPlaceAsync(OrderDraft draft, string reason)
			=> Assert.Contains(reason, (await Assert.ThrowsAsync<UserFacingException>(() => _data.PlaceAsync(draft))).Message);

		private async Task<int> MemberWithCartAsync(params ProdProductSku[] skus)
		{
			var member = await _data.MemberAsync();
			await using var scope = database.NewScope();
			scope.Db.OrdShoppingCarts.Add(new OrdShoppingCart
			{
				UserNumberId = member,
				CreatedDate = TaiwanTime.Now,
				OrdShoppingCartItems = skus.Select(s => new OrdShoppingCartItem { ProductId = s.ProductId, SkuId = s.SkuId, Qty = 1, UnitPrice = 100, CreatedDate = TaiwanTime.Now }).ToList()
			});
			await scope.Db.SaveChangesAsync();
			return member;
		}

		/// <summary>會員打開購物車；chosen 是選過的配送方式，options 是結帳可以選的</summary>
		private async Task<CartDto> CartAsync(int member, int? chosen, params int[] options)
		{
			await _data.CheckoutOptionsAsync(options);
			await using var scope = database.NewScope();
			var shipping = new ShippingOptionsService(scope.Db);
			var cart = new CartService(scope.Db, scope.Get<IOrderCalculationService>(), scope.Get<OrderPlacer>(), scope.Get<IECPayService>(), shipping);
			return await cart.GetAsync(member, null, chosen);
		}
	}
}
