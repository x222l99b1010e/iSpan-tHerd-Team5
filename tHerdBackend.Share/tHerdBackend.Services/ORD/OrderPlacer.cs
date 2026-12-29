using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.DTOs.SUP.Stock;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.ORD
{
	/// <summary>成立訂單：算金額、存訂單與明細、記錄折扣、核銷優惠券、扣庫存，要嘛全部成功、要嘛都不算</summary>
	public class OrderPlacer
	{
		// 送綠界時只開放信用卡
		private const string CreditCardCode = "01";

		private readonly tHerdDBContext _db;
		private readonly IOrderCalculationService _calculation;
		private readonly IStockService _stock;

		public OrderPlacer(tHerdDBContext db, IOrderCalculationService calculation, IStockService stock)
		{
			_db = db;
			_calculation = calculation;
			_stock = stock;
		}

		public Task<(OrdOrder Order, CalculationResult Amount)> PlaceAsync(OrderDraft draft, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				if (draft.Items.Count == 0) throw new UserFacingException("購物車是空的");
				await _db.EnsureCanBuyAsync(draft.UserNumberId, ct);

				var amount = await _calculation.CalculateAsync(draft.UserNumberId, draft.Items, draft.CouponCode, draft.LogisticsId, ct);
				Check(amount, draft.ExpectedTotal);

				var paymentConfigId = await _db.OrdPaymentConfigs.Where(p => p.PaymentCode == CreditCardCode)
					.Select(p => (int?)p.PaymentConfigId).FirstOrDefaultAsync(ct)
					?? throw new UserFacingException("還沒有設定付款方式，不能建立訂單");

				var now = TaiwanTime.Now;
				var order = new OrdOrder
				{
					OrderNo = await OrderNumbers.NextAsync(_db, ct),
					UserNumberId = draft.UserNumberId,
					OrderStatusId = OrderStatuses.Pending,
					PaymentStatus = PaymentStatuses.Pending,
					ShippingStatusId = ShippingStatuses.Unshipped,
					Subtotal = amount.Subtotal,
					DiscountTotal = amount.Discount,
					ShippingFee = amount.ShippingFee,
					LogisticsId = draft.LogisticsId,
					PaymentConfigId = paymentConfigId,
					ReceiverName = draft.ReceiverName,
					ReceiverPhone = draft.ReceiverPhone,
					ReceiverAddress = draft.ReceiverAddress,
					IsVisibleToMember = true,
					CreatedDate = now,
					OrdOrderItems = amount.Items.ConvertAll(i => new OrdOrderItem { ProductId = i.ProductId, SkuId = i.SkuId, UnitPrice = i.Price, Qty = i.Quantity })
				};
				_db.OrdOrders.Add(order);
				await _db.SaveChangesAsync(ct);

				await SaveDiscountsAsync(order, amount, now, ct);
				await SellAsync(order, amount, draft.StockUserId, ct);
				return (order, amount);
			}, ct);

		private static void Check(CalculationResult amount, decimal? expectedTotal)
		{
			var problems = amount.Items.Where(i => i.Problem != null)
				.Select(i => i.ProductName.Length > 0 ? $"「{i.ProductName}」{i.Problem}" : i.Problem).ToList();
			if (problems.Count > 0) throw new UserFacingException(string.Join('\n', problems));
			if (amount.IsCouponInvalid) throw new UserFacingException(amount.CouponMessage + "。請取消這張優惠券再結帳");
			if (amount.ShippingError != null) throw new UserFacingException(amount.ShippingError);
			if (expectedTotal is { } expected && expected != amount.Total)
				throw new UserFacingException($"應付金額已經變成 {amount.Total.ToMoney()}，請確認後再按一次結帳");
			// 綠界最少要收 1 元
			if (amount.Total < 1) throw new UserFacingException("折扣後是 0 元，沒辦法用信用卡付款，請聯絡客服");
		}

		private async Task SaveDiscountsAsync(OrdOrder order, CalculationResult amount, DateTime now, CancellationToken ct)
		{
			foreach (var brand in amount.BrandDiscounts)
			{
				_db.OrdOrderAdjustments.Add(new OrdOrderAdjustment
				{
					OrderId = order.OrderId,
					Kind = AdjustmentKinds.Brand,
					Scope = AdjustmentKinds.Brand,
					BrandId = brand.BrandId,
					Method = AdjustmentKinds.ByPercentage,
					DiscountRate = brand.Rate,
					AdjustmentAmount = -brand.Amount,
					CreatedDate = now
				});
				// 商品之後可能換品牌，所以每項商品各記一筆，單件退款照這裡算
				var skuIds = amount.Items.Where(i => i.BrandId == brand.BrandId).Select(i => i.SkuId).ToHashSet();
				_db.OrdOrderItemAdjustments.AddRange(order.OrdOrderItems.Where(i => skuIds.Contains(i.SkuId)).Select(i => new OrdOrderItemAdjustment
				{
					OrderId = order.OrderId,
					OrderItemId = i.OrderItemId,
					Kind = AdjustmentKinds.Brand,
					Method = AdjustmentKinds.ByPercentage,
					DiscountRate = brand.Rate,
					Amount = (BrandPricing.UnitPrice(i.UnitPrice, brand.Rate) - i.UnitPrice) * i.Qty,
					CreatedDate = now
				}));
			}
			if (amount.Coupon is { } coupon)
			{
				_db.OrdOrderAdjustments.Add(new OrdOrderAdjustment
				{
					OrderId = order.OrderId,
					Kind = AdjustmentKinds.Coupon,
					Scope = AdjustmentKinds.WholeOrder,
					CouponId = coupon.CouponId,
					Code = coupon.CouponCode,
					Method = AdjustmentKinds.ByAmount,
					AdjustmentAmount = -coupon.DiscountAmount,
					CreatedDate = now
				});
				// 同一張券被兩筆結帳同時使用時，只有一筆會成功
				var used = await _db.UserCouponWallets
					.Where(w => w.CouponWalletId == coupon.CouponWalletId && w.UserNumberId == order.UserNumberId && w.Status == WalletCoupons.Unused)
					.ExecuteUpdateAsync(set => set.SetProperty(w => w.Status, WalletCoupons.Used).SetProperty(w => w.UsedDate, now), ct);
				if (used == 0) throw new UserFacingException("這張優惠券剛剛用在別的訂單了，請重新選擇");
			}
			await _db.SaveChangesAsync(ct);
		}

		private async Task SellAsync(OrdOrder order, CalculationResult amount, int stockUserId, CancellationToken ct)
		{
			try
			{
				var lines = order.OrdOrderItems.Select(i => new OrderStockLine(i.OrderItemId, i.SkuId, i.Qty)).ToList();
				await _stock.SellAsync(lines, stockUserId, $"訂單編號：{order.OrderNo}", ct);
			}
			catch (StockShortageException shortage)
			{
				// 算金額之後被別人買走
				var name = amount.Items.First(i => i.SkuId == shortage.SkuId).ProductName;
				throw new UserFacingException($"「{name}」剛剛賣完了或庫存不夠，請調整數量再結帳");
			}
		}
	}

	/// <summary>訂單折扣（ORD_OrderAdjustment 與 ORD_OrderItemAdjustment）的來源、範圍與算法</summary>
	public static class AdjustmentKinds
	{
		public const string Brand = "brand";
		public const string Coupon = "coupon";

		/// <summary>範圍是整張訂單；品牌折扣的範圍寫的是 Brand</summary>
		public const string WholeOrder = "order";

		public const string ByPercentage = "percentage";
		public const string ByAmount = "fixed";
	}
}
