using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.DTOs.SUP.Stock;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.ORD
{
	/// <summary>核准退換貨：補寄時扣庫存，退款照實付的金額算</summary>
	[Collection(DatabaseCollection.Name)]
	public class ReturnReviewTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Fact]
		public async Task 核准補寄時照核可的件數扣庫存()
		{
			var sku = await _data.StockedSkuAsync(qty: 10);
			var request = await RequestAsync((sku.SkuId, 3), qty: 2);

			var (message, errors) = await ApproveAsync(request, approvedQty: 1);

			Assert.Empty(errors);
			Assert.Contains("庫存扣掉 1 件", message);
			var stock = await _data.StockOfAsync(sku.SkuId);
			Assert.Equal((6, 6), (stock.Total, stock.Batches.Values.Sum()));
			await using var scope = database.NewScope();
			var history = await scope.Db.SupStockHistories.SingleAsync(h => h.ChangeType == StockMovementTypes.Reship && h.StockBatch.SkuId == sku.SkuId);
			Assert.Equal((1, 7, 6, TestData.StaffId), (history.ChangeQty, history.BeforeQty, history.AfterQty, history.Reviser));
		}

		[Fact]
		public async Task 結案時不會再扣一次()
		{
			var sku = await _data.StockedSkuAsync(qty: 10);
			var request = await RequestAsync((sku.SkuId, 3), qty: 2);
			await ApproveAsync(request, approvedQty: 2);

			await using (var scope = database.NewScope())
				await scope.Get<IReturnAdminService>().CompleteAsync(new ReturnCompleteDto { ReturnRequestId = request }, TestData.StaffId);

			Assert.Equal(5, (await _data.StockOfAsync(sku.SkuId)).Total);
		}

		[Fact]
		public async Task 補寄先出快到期的批號而且不出過期的()
		{
			var sku = await _data.SkuAsync();
			var late = await _data.StockInAsync(sku.SkuId, 5, expireInDays: 20);
			var request = await RequestAsync((sku.SkuId, 3), qty: 3);
			var early = await _data.StockInAsync(sku.SkuId, 2, expireInDays: 10);
			var expired = await _data.StockInAsync(sku.SkuId, 5, expireInDays: -1);

			await ApproveAsync(request, approvedQty: 3);

			var stock = await _data.StockOfAsync(sku.SkuId);
			Assert.Equal((0, 1, 5), (stock[early], stock[late], stock[expired]));
			var details = await DetailsAsync(request);
			Assert.Equal([(early, 2), (late, 1)], details.Reshipped.Select(r => (r.BatchNumber, r.Qty)));
		}

		[Fact]
		public async Task 庫存不夠時不能核准補寄但可以改成退款()
		{
			var sku = await _data.StockedSkuAsync(qty: 4);
			await _data.StockInAsync(sku.SkuId, 5, expireInDays: -1);
			var request = await RequestAsync((sku.SkuId, 3), qty: 2);
			Assert.Equal(1, Assert.Single((await DetailsAsync(request)).Items).SellableQty);

			var error = Assert.Single((await ApproveAsync(request, approvedQty: 2)).Errors);

			Assert.Equal(("Items[0].ApprovedQty", "庫存只剩 1 件，不夠補寄"), (error.Field, error.Message));
			Assert.Equal(6, (await _data.StockOfAsync(sku.SkuId)).Total);
			Assert.Equal(ReturnStatuses.Pending, (await DetailsAsync(request)).Status);

			Assert.Empty((await ApproveAsync(request, approvedQty: 2, ReturnCodes.Refund)).Errors);
			Assert.Equal(6, (await _data.StockOfAsync(sku.SkuId)).Total);
		}

		[Fact]
		public async Task 整筆補寄扣掉全部商品但已經退款的不寄()
		{
			var (first, second) = (await _data.StockedSkuAsync(qty: 10), await _data.StockedSkuAsync(qty: 10));
			var order = await DeliveredAsync((first.SkuId, 3), (second.SkuId, 2));
			await AddAsync(order, r =>
			{
				(r.RequestType, r.Status) = (ReturnCodes.Refund, ReturnStatuses.Done);
				r.OrdReturnItems.Add(Item(order.OrdOrderItems.Single(i => i.SkuId == first.SkuId), 1, refunded: 1));
			});
			// 早期的整筆申請有自己的明細和退款件數，那不是之前退掉的
			var request = await AddAsync(order, r =>
			{
				r.RefundScope = ReturnCodes.ScopeOrder;
				r.OrdReturnItems.Add(Item(order.OrdOrderItems.Single(i => i.SkuId == second.SkuId), 2, refunded: 2));
			});

			var (message, errors) = await ApproveAsync(request);

			Assert.Empty(errors);
			Assert.Contains("庫存扣掉 4 件", message);
			Assert.Equal((5, 6), ((await _data.StockOfAsync(first.SkuId)).Total, (await _data.StockOfAsync(second.SkuId)).Total));
		}

		[Fact]
		public async Task 整筆補寄有一項不夠就全部不扣()
		{
			var (enough, shortage) = (await _data.StockedSkuAsync(qty: 10), await _data.StockedSkuAsync(qty: 3));
			var order = await DeliveredAsync((enough.SkuId, 2), (shortage.SkuId, 2));
			var request = await AddAsync(order, r => r.RefundScope = ReturnCodes.ScopeOrder);

			var error = Assert.Single((await ApproveAsync(request)).Errors);

			Assert.Equal(nameof(ReturnReviewDto.Handling), error.Field);
			Assert.Contains($"「{shortage.Product.ProductName}」庫存只剩 1 件", error.Message);
			Assert.Equal((8, 1), ((await _data.StockOfAsync(enough.SkuId)).Total, (await _data.StockOfAsync(shortage.SkuId)).Total));
		}

		[Fact]
		public async Task 還沒出貨的訂單不能補寄()
		{
			var sku = await _data.StockedSkuAsync(qty: 10);
			var order = await DeliveredAsync((sku.SkuId, 3));
			var request = await AddAsync(order, r => r.RefundScope = ReturnCodes.ScopeOrder);
			await using (var scope = database.NewScope())
				await scope.Db.OrdOrders.Where(o => o.OrderId == order.OrderId).ExecuteUpdateAsync(set => set.SetProperty(o => o.ShippingStatusId, ShippingStatuses.BeforeShipment[0]));

			var error = Assert.Single((await ApproveAsync(request)).Errors);

			Assert.Contains("還沒出貨", error.Message);
			Assert.Equal(7, (await _data.StockOfAsync(sku.SkuId)).Total);
		}

		[Theory]
		[InlineData(PaymentStatuses.Refunding, OrderStatuses.Returning, "退款中")]
		[InlineData(PaymentStatuses.Refunded, OrderStatuses.Returning, "已經退款")]
		[InlineData(PaymentStatuses.Paid, OrderStatuses.Cancelled, "已經取消")]
		public async Task 訂單已經退款或取消時只能駁回(string payment, string status, string reason)
		{
			var sku = await _data.StockedSkuAsync(qty: 10);
			var order = await DeliveredAsync((sku.SkuId, 2));
			var request = await AddAsync(order, r => r.OrdReturnItems.Add(Item(order.OrdOrderItems.Single(), 2)));
			await using (var scope = database.NewScope())
				await scope.Db.OrdOrders.Where(o => o.OrderId == order.OrderId)
					.ExecuteUpdateAsync(set => set.SetProperty(o => o.PaymentStatus, payment).SetProperty(o => o.OrderStatusId, status));

			Assert.Contains(reason, (await DetailsAsync(request)).WhyNotApprove);
			foreach (var handling in new[] { ReturnCodes.Refund, ReturnCodes.Reship })
				Assert.Contains(reason, (await Assert.ThrowsAsync<UserFacingException>(() => ApproveAsync(request, 2, handling))).Message);
			Assert.Equal(8, (await _data.StockOfAsync(sku.SkuId)).Total);

			await using (var scope = database.NewScope())
				Assert.Empty((await scope.Get<IReturnAdminService>().ReviewAsync(new ReturnReviewDto { ReturnRequestId = request, Comment = "測試" }, TestData.StaffId)).Errors);
			Assert.Equal(ReturnStatuses.Rejected, (await DetailsAsync(request)).Status);
		}

		[Theory]
		[InlineData(ReturnStatuses.Pending, true)]
		[InlineData(ReturnStatuses.Rejected, false)]
		public async Task 把訂單改成已退款時提醒還有申請在處理(string status, bool isReminded)
		{
			var sku = await _data.StockedSkuAsync(qty: 10);
			var order = await DeliveredAsync((sku.SkuId, 2));
			await AddAsync(order, r => r.Status = status);

			await using var scope = database.NewScope();
			var message = await scope.Get<IOrderAdminService>().ChangeStatusAsync(new OrderStatusChangeDto
			{
				OrderId = order.OrderId, Field = OrderStatusField.Payment, From = PaymentStatuses.Paid, To = PaymentStatuses.Refunded
			}, TestData.StaffId);

			Assert.Equal(isReminded, message.Contains("退換貨申請還沒結案"));
		}

		[Fact]
		public async Task 補寄過的商品可以再核准退款()
		{
			var sku = await _data.StockedSkuAsync(price: 100, qty: 10);
			var order = await DeliveredAsync((sku.SkuId, 2));
			var item = order.OrdOrderItems.Single();
			await AddAsync(order, r =>
			{
				r.Status = ReturnStatuses.Done;
				var reshipped = Item(item, 2);
				(reshipped.ApprovedQty, reshipped.ReshipQty) = (2, 2);
				r.OrdReturnItems.Add(reshipped);
			});
			var request = await AddAsync(order, r => r.OrdReturnItems.Add(Item(item, 2)));

			var (message, errors) = await ApproveAsync(request, 2, ReturnCodes.Refund);

			Assert.Empty(errors);
			Assert.Contains("應退 NT$200", message);
		}

		[Fact]
		public async Task 已經退款的件數不能再退()
		{
			var sku = await _data.StockedSkuAsync(qty: 10);
			var order = await DeliveredAsync((sku.SkuId, 2));
			var item = order.OrdOrderItems.Single();
			await AddAsync(order, r =>
			{
				r.Status = ReturnStatuses.Done;
				r.OrdReturnItems.Add(Item(item, 1, refunded: 1));
			});
			var request = await AddAsync(order, r => r.OrdReturnItems.Add(Item(item, 2)));

			var error = Assert.Single((await ApproveAsync(request, 2, ReturnCodes.Refund)).Errors);

			Assert.Equal("請填 0 到 1", error.Message);
		}

		[Fact]
		public async Task 好幾個人同時核准不會多扣()
		{
			var sku = await _data.StockedSkuAsync(qty: 10);
			var requests = new[] { await RequestAsync((sku.SkuId, 2), qty: 2), await RequestAsync((sku.SkuId, 2), qty: 2), await RequestAsync((sku.SkuId, 2), qty: 2) };
			var forms = new List<ReturnReviewDto>();
			foreach (var request in requests.Concat(requests)) forms.Add(await FormAsync(request, 2, ReturnCodes.Reship));

			await Concurrently.RunAsync(database, forms.Count, (scope, i) => scope.Get<IReturnAdminService>().ReviewAsync(forms[i], TestData.StaffId));

			// 賣掉 6 件剩 4 件，三張各補寄 2 件，只有兩張夠
			var stock = await _data.StockOfAsync(sku.SkuId);
			Assert.Equal((0, 0), (stock.Total, stock.Batches.Values.Sum()));
			await using var check = database.NewScope();
			Assert.Equal(2, await check.Db.OrdReturnRequests.CountAsync(r => requests.Contains(r.ReturnRequestId) && r.Status == ReturnStatuses.Reshipping));
		}

		[Fact]
		public async Task 下單後商品換了品牌仍照實付退款()
		{
			var discounted = await _data.StockedSkuAsync(price: 335, change: s => TestData.Discount(s, 0.7m));
			var full = await _data.StockedSkuAsync(price: 500);
			var order = await DeliveredAsync((discounted.SkuId, 2), (full.SkuId, 2));
			var request = await AddAsync(order, r => r.OrdReturnItems = order.OrdOrderItems.Select(i => Item(i, i.Qty)).ToList());
			// 兩個商品互換品牌：打過折的改到沒折扣的品牌，原價買的改到打折中的品牌
			await MoveToBrandAsync(discounted, full.Product.BrandId);
			await MoveToBrandAsync(full, discounted.Product.BrandId);

			var (message, errors) = await ApproveAsync(request, approvedQty: 2, ReturnCodes.Refund);

			Assert.Empty(errors);
			var refunds = (await DetailsAsync(request)).Items.ToDictionary(i => i.ProductName, i => i.RefundAmount);
			Assert.Equal((470, 1000), (refunds[discounted.Product.ProductName], refunds[full.Product.ProductName]));
			Assert.Equal(1470, order.Subtotal - order.DiscountTotal);
			Assert.Contains("應退 NT$1,470", message);
		}

		[Fact]
		public async Task 用優惠券的訂單按比例退款()
		{
			var member = await _data.MemberAsync();
			var sku = await _data.StockedSkuAsync(price: 300, change: s => TestData.Discount(s, 0.9m));
			var coupon = await _data.OwnedCouponAsync(member);
			var order = await DeliveredAsync(await _data.DraftAsync(member, coupon.CouponCode, null, (sku.SkuId, 2)));
			var request = await AddAsync(order, r => r.OrdReturnItems.Add(Item(order.OrdOrderItems.Single(), 1)));

			await ApproveAsync(request, approvedQty: 1, ReturnCodes.Refund);

			// 600 元折 100 元，每件實付 250 元；優惠券折得比較多，品牌的 9 折沒有用到
			Assert.Equal(250, Assert.Single((await DetailsAsync(request)).Items).RefundAmount);
		}

		[Fact]
		public async Task 除不盡時分次退完剛好是實付的金額()
		{
			var member = await _data.MemberAsync();
			var (first, second) = (await _data.StockedSkuAsync(price: 333), await _data.StockedSkuAsync(price: 101));
			var coupon = await _data.OwnedCouponAsync(member);
			var order = await DeliveredAsync(await _data.DraftAsync(member, coupon.CouponCode, null, (first.SkuId, 3), (second.SkuId, 1)));

			decimal refunded = 0;
			foreach (var item in order.OrdOrderItems.SelectMany(i => Enumerable.Repeat(i, i.Qty)))
			{
				var request = await AddAsync(order, r => r.OrdReturnItems.Add(Item(item, 1)));
				var preview = Assert.Single((await DetailsAsync(request)).Items).RefundAmounts[1];
				Assert.Empty((await ApproveAsync(request, approvedQty: 1, ReturnCodes.Refund)).Errors);
				var saved = Assert.Single((await DetailsAsync(request)).Items).RefundAmount;
				Assert.Equal(preview, saved);
				refunded += saved;
			}

			Assert.Equal(1000, order.Subtotal - order.DiscountTotal);
			Assert.Equal(1000, refunded);
		}

		[Fact]
		public async Task 一次退三件除不盡時存檔後金額不會變()
		{
			var member = await _data.MemberAsync();
			var sku = await _data.StockedSkuAsync(price: 333);
			var coupon = await _data.OwnedCouponAsync(member);
			var order = await DeliveredAsync(await _data.DraftAsync(member, coupon.CouponCode, null, (sku.SkuId, 3)));
			var request = await AddAsync(order, r => r.OrdReturnItems.Add(Item(order.OrdOrderItems.Single(), 3)));

			var (message, _) = await ApproveAsync(request, approvedQty: 3, ReturnCodes.Refund);

			Assert.Contains("應退 NT$899", message);
			Assert.Equal(899, Assert.Single((await DetailsAsync(request)).Items).RefundAmount);
		}

		private async Task MoveToBrandAsync(ProdProductSku sku, int brandId)
		{
			await using var scope = database.NewScope();
			await scope.Db.ProdProducts.Where(p => p.ProductId == sku.ProductId).ExecuteUpdateAsync(set => set.SetProperty(p => p.BrandId, brandId));
		}

		/// <summary>已送達的訂單，和其中一項商品的補寄申請</summary>
		private async Task<int> RequestAsync((int SkuId, int Qty) bought, int qty)
		{
			var order = await DeliveredAsync(bought);
			return await AddAsync(order, r => r.OrdReturnItems.Add(Item(order.OrdOrderItems.Single(), qty)));
		}

		private async Task<OrdOrder> DeliveredAsync(params (int SkuId, int Qty)[] items)
			=> await DeliveredAsync(await _data.DraftAsync(await _data.MemberAsync(), items: items));

		private async Task<OrdOrder> DeliveredAsync(OrderDraft draft)
		{
			var (order, _) = await _data.PlaceAsync(draft);
			await using var scope = database.NewScope();
			var saved = await scope.Db.OrdOrders.Include(o => o.OrdOrderItems).SingleAsync(o => o.OrderId == order.OrderId);
			(saved.PaymentStatus, saved.ShippingStatusId, saved.DeliveredDate) = (PaymentStatuses.Paid, ShippingStatuses.Delivered, TaiwanTime.Now);
			await scope.Db.SaveChangesAsync();
			return saved;
		}

		private async Task<int> AddAsync(OrdOrder order, Action<OrdReturnRequest> change)
		{
			var request = new OrdReturnRequest
			{
				OrderId = order.OrderId,
				RequestType = ReturnCodes.Reship,
				RefundScope = ReturnCodes.ScopeItems,
				Status = ReturnStatuses.Pending,
				ReasonCode = "other",
				CreatedDate = TaiwanTime.Now
			};
			change(request);
			await using var scope = database.NewScope();
			scope.Db.OrdReturnRequests.Add(request);
			await scope.Db.SaveChangesAsync();
			return request.ReturnRequestId;
		}

		private static OrdReturnItem Item(OrdOrderItem item, int qty, int refunded = 0) => new()
		{
			OrderId = item.OrderId,
			OrderItemId = item.OrderItemId,
			Qty = qty,
			ApprovedQty = refunded,
			RefundQty = refunded,
			CreatedDate = TaiwanTime.Now
		};

		private async Task<ReturnDetailsDto> DetailsAsync(int request)
		{
			await using var scope = database.NewScope();
			return (await scope.Get<IReturnAdminService>().GetDetailsAsync(request))!;
		}

		private async Task<ReturnReviewDto> FormAsync(int request, int? approvedQty, string handling) => new()
		{
			ReturnRequestId = request,
			Approve = true,
			Handling = handling,
			Comment = "測試",
			Items = (await DetailsAsync(request)).Items.ConvertAll(i => new ReturnReviewItemDto { RmaItemId = i.RmaItemId, ApprovedQty = approvedQty })
		};

		private async Task<(string Message, List<FieldError> Errors)> ApproveAsync(int request, int? approvedQty = null, string handling = ReturnCodes.Reship)
		{
			var form = await FormAsync(request, approvedQty, handling);
			await using var scope = database.NewScope();
			return await scope.Get<IReturnAdminService>().ReviewAsync(form, TestData.StaffId);
		}
	}
}
