using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.ORD;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.ORD
{
	/// <summary>結帳：金額、扣庫存、核銷優惠券</summary>
	[Collection(DatabaseCollection.Name)]
	public class OrderPlacementTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Fact]
		public async Task 成立訂單會扣庫存並等待付款()
		{
			var member = await _data.MemberAsync();
			var sku = await _data.StockedSkuAsync(price: 300, qty: 5);

			var (order, amount) = await _data.PlaceAsync(await _data.DraftAsync(member, items: (sku.SkuId, 2)));

			Assert.Equal((600, 0, TestData.ShippingFee), (amount.Subtotal, amount.Discount, amount.ShippingFee));
			var saved = await _data.FindOrderAsync(order.OrderId);
			Assert.Equal((600, 0, TestData.ShippingFee), (saved.Subtotal, saved.DiscountTotal, saved.ShippingFee));
			Assert.Equal((PaymentStatuses.Pending, ShippingStatuses.Unshipped, OrderStatuses.Pending), (saved.PaymentStatus, saved.ShippingStatusId, saved.OrderStatusId));
			Assert.Equal(3, (await _data.StockOfAsync(sku.SkuId)).Total);
		}

		[Theory]
		[InlineData(1499, 80)]
		[InlineData(1500, 0)]
		public async Task 小計滿一千五免運費(int price, int shippingFee)
		{
			var member = await _data.MemberAsync();
			var sku = await _data.StockedSkuAsync(price);

			var (_, amount) = await _data.PlaceAsync(await _data.DraftAsync(member, items: (sku.SkuId, 1)));

			Assert.Equal(shippingFee, amount.ShippingFee);
		}

		[Fact]
		public async Task 滿額免運看折扣前的小計()
		{
			var member = await _data.MemberAsync();
			var sku = await _data.StockedSkuAsync(price: 1500);
			var coupon = await _data.OwnedCouponAsync(member);

			var (_, amount) = await _data.PlaceAsync(await _data.DraftAsync(member, coupon.CouponCode, null, (sku.SkuId, 1)));

			Assert.Equal((100, 0, 1400), (amount.Discount, amount.ShippingFee, amount.Total));
		}

		[Fact]
		public async Task 優惠券折比較多時用優惠券()
		{
			var member = await _data.MemberAsync();
			var sku = await _data.StockedSkuAsync(price: 500, change: s => TestData.Discount(s, 0.9m));
			var coupon = await _data.OwnedCouponAsync(member);

			var (order, amount) = await _data.PlaceAsync(await _data.DraftAsync(member, coupon.CouponCode, null, (sku.SkuId, 1)));

			Assert.Equal(100, amount.Discount);
			var saved = await _data.FindOrderAsync(order.OrderId);
			Assert.Empty(saved.OrdOrderItemAdjustments);
			var adjustment = Assert.Single(saved.OrdOrderAdjustments);
			Assert.Equal((AdjustmentKinds.Coupon, -100, coupon.CouponId), (adjustment.Kind, adjustment.AdjustmentAmount, adjustment.CouponId));
			var used = Assert.Single(await _data.WalletAsync(coupon.CouponId));
			Assert.NotEqual(WalletCoupons.Unused, used.Status);
			Assert.NotNull(used.UsedDate);
		}

		[Fact]
		public async Task 品牌折扣折比較多時留著優惠券()
		{
			var member = await _data.MemberAsync();
			var sku = await _data.StockedSkuAsync(price: 500, change: s => TestData.Discount(s, 0.7m));
			var coupon = await _data.OwnedCouponAsync(member);

			var (order, amount) = await _data.PlaceAsync(await _data.DraftAsync(member, coupon.CouponCode, null, (sku.SkuId, 2)));

			Assert.Equal(300, amount.Discount);
			var adjustment = Assert.Single((await _data.FindOrderAsync(order.OrderId)).OrdOrderAdjustments);
			Assert.Equal((AdjustmentKinds.Brand, -300), (adjustment.Kind, adjustment.AdjustmentAmount));
			Assert.Equal(WalletCoupons.Unused, Assert.Single(await _data.WalletAsync(coupon.CouponId)).Status);
		}

		[Fact]
		public async Task 每項商品各自記下品牌折扣()
		{
			var member = await _data.MemberAsync();
			var discounted = await _data.StockedSkuAsync(price: 335, change: s => TestData.Discount(s, 0.7m));
			var full = await _data.StockedSkuAsync(price: 500);

			var (order, amount) = await _data.PlaceAsync(await _data.DraftAsync(member, items: [(discounted.SkuId, 2), (full.SkuId, 1)]));

			var saved = await _data.FindOrderAsync(order.OrderId);
			var item = Assert.Single(saved.OrdOrderItemAdjustments);
			Assert.Equal(order.OrdOrderItems.Single(i => i.SkuId == discounted.SkuId).OrderItemId, item.OrderItemId);
			// 335 元打 7 折是 234.5 元，一件收 235 元
			Assert.Equal((AdjustmentKinds.Brand, 0.7m, -200), (item.Kind, item.DiscountRate, item.Amount));
			Assert.Equal((200, -200), (amount.Discount, saved.OrdOrderAdjustments.Sum(a => a.AdjustmentAmount)));
		}

		[Fact]
		public async Task 沒到門檻的優惠券不能用()
		{
			var member = await _data.MemberAsync();
			var sku = await _data.StockedSkuAsync(price: 499);
			var coupon = await _data.OwnedCouponAsync(member, threshold: "500");

			await AssertRejectedAsync(await _data.DraftAsync(member, coupon.CouponCode, null, (sku.SkuId, 1)), sku, "還差 NT$1");
		}

		[Fact]
		public async Task 別人的優惠券不能用()
		{
			var member = await _data.MemberAsync();
			var sku = await _data.StockedSkuAsync();
			var coupon = await _data.OwnedCouponAsync(await _data.MemberAsync());

			await AssertRejectedAsync(await _data.DraftAsync(member, coupon.CouponCode, null, (sku.SkuId, 1)), sku, "您的券夾裡沒有這張優惠券");
		}

		[Fact]
		public async Task 金額和會員看到的不同時不成立訂單()
		{
			var member = await _data.MemberAsync();
			var sku = await _data.StockedSkuAsync(price: 300);

			await AssertRejectedAsync(await _data.DraftAsync(member, null, expectedTotal: 300, (sku.SkuId, 1)), sku, "應付金額已經變成 NT$380");
		}

		[Fact]
		public async Task 下架的商品不能買()
		{
			var member = await _data.MemberAsync();
			var sku = await _data.StockedSkuAsync(change: s => s.Product.IsPublished = false);

			await AssertRejectedAsync(await _data.DraftAsync(member, items: (sku.SkuId, 1)), sku, "商品已下架");
		}

		[Fact]
		public async Task 過期的批號不能賣()
		{
			var member = await _data.MemberAsync();
			var sku = await _data.StockedSkuAsync(qty: 5, expireInDays: -1);
			await _data.StockInAsync(sku.SkuId, 2, expireInDays: 30);

			await AssertRejectedAsync(await _data.DraftAsync(member, items: (sku.SkuId, 3)), sku, "庫存只剩 2 件");
		}

		[Fact]
		public async Task 其中一項買不到時整張訂單都不成立()
		{
			var member = await _data.MemberAsync();
			var enough = await _data.StockedSkuAsync(qty: 5);
			var soldOut = await _data.SkuAsync();

			await AssertRejectedAsync(await _data.DraftAsync(member, null, null, (enough.SkuId, 1), (soldOut.SkuId, 1)), enough, "已售完");
		}

		[Fact]
		public async Task 最後一件同時被搶購時只有一個人買到()
		{
			const int buyers = 6;
			var sku = await _data.StockedSkuAsync(qty: 1);
			var members = new int[buyers];
			var drafts = new OrderDraft[buyers];
			for (var i = 0; i < buyers; i++)
			{
				members[i] = await _data.MemberAsync();
				drafts[i] = await _data.DraftAsync(members[i], items: (sku.SkuId, 1));
			}

			var succeeded = await Concurrently.RunAsync(database, buyers, (scope, i) => scope.Get<OrderPlacer>().PlaceAsync(drafts[i]));

			Assert.Equal(1, succeeded);
			Assert.Equal(1, await _data.OrderCountAsync(members));
			Assert.Equal(0, (await _data.StockOfAsync(sku.SkuId)).Total);
		}

		[Fact]
		public async Task 同一張優惠券同時用在好幾筆結帳時只有一筆成功()
		{
			const int attempts = 4;
			var member = await _data.MemberAsync();
			var sku = await _data.StockedSkuAsync(qty: 10);
			var coupon = await _data.OwnedCouponAsync(member);
			var draft = await _data.DraftAsync(member, coupon.CouponCode, null, (sku.SkuId, 2));

			var succeeded = await Concurrently.RunAsync(database, attempts, (scope, _) => scope.Get<OrderPlacer>().PlaceAsync(draft));

			Assert.Equal(1, succeeded);
			Assert.Equal(1, await _data.OrderCountAsync(member));
			Assert.Equal(8, (await _data.StockOfAsync(sku.SkuId)).Total);
		}

		/// <summary>擋下來的原因對，而且沒有留下訂單、庫存也沒有變</summary>
		private async Task AssertRejectedAsync(OrderDraft draft, ProdProductSku sku, string reason)
		{
			var before = (await _data.StockOfAsync(sku.SkuId)).Total;

			var error = await Assert.ThrowsAsync<UserFacingException>(() => _data.PlaceAsync(draft));

			Assert.Contains(reason, error.Message);
			Assert.Equal(0, await _data.OrderCountAsync(draft.UserNumberId));
			Assert.Equal(before, (await _data.StockOfAsync(sku.SkuId)).Total);
		}
	}
}
