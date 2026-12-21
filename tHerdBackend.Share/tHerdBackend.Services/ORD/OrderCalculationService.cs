using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.ORD
{
    public interface IOrderCalculationService
    {
        /// <summary>
        /// 試算訂單金額。單價一律依 SkuId 從資料庫讀（忽略 items 帶的 SalePrice），
        /// 優惠券只有會員錢包裡有一張未使用的才給折扣。
        /// </summary>
        Task<CalculationResult> CalculateAsync(int? userNumberId, List<OrderItemDto> items, string? couponCode, int? logisticsId = null);
    }

    public class OrderCalculationService : IOrderCalculationService
    {
        private readonly tHerdDBContext _context;
        private readonly IMktPromotionService _promotionService;
        private readonly ILogisticsRateService _logisticsRateService;

        // 預設物流商（前台沒有選物流時）
        private const int DefaultLogisticsId = 1000;

		public OrderCalculationService(tHerdDBContext context, IMktPromotionService promotionService, ILogisticsRateService logisticsRateService)
		{
			_context = context;
			_promotionService = promotionService;
			_logisticsRateService = logisticsRateService;
		}

		public async Task<CalculationResult> CalculateAsync(int? userNumberId, List<OrderItemDto> items, string? couponCode, int? logisticsId = null)
		{
			// 單價以資料庫為準：前端送來的 SalePrice 可以被竄改，不能拿來算錢
			var skuIds = items.Select(x => x.SkuId).Distinct().ToList();
			var dbPrices = await _context.ProdProductSkus
				.AsNoTracking()
				.Where(s => skuIds.Contains(s.SkuId))
				.Select(s => new { s.SkuId, Price = s.SalePrice > 0 ? s.SalePrice : s.UnitPrice })
				.ToDictionaryAsync(s => s.SkuId, s => s.Price);
			foreach (var item in items)
			{
				// 優惠價 0 視為沒有優惠價（改用單價）；兩者都不是正數就不能成交
				if (!dbPrices.TryGetValue(item.SkuId, out var price) || price == null || price <= 0)
					throw new UserFacingException($"商品沒有售價：SKU {item.SkuId}");
				item.SalePrice = price.Value;
			}

			decimal subtotal = items.Sum(x => x.SalePrice * x.Quantity);

			// === 運費：滿 1500 免運；未滿時依每個品項的重量 × 數量加總，套物流商費率 ===
			// 直接呼叫運費服務（同一個 DbContext），算不出來時不收固定運費，而是回錯誤讓使用者知道
			decimal shippingFee = 0;
			if (subtotal < 1500 && items.Any())
			{
				var ship = await _logisticsRateService.CalculateOrderShippingFeeAsync(
					items.Select(x => (x.SkuId, x.Quantity)).ToList(),
					logisticsId ?? DefaultLogisticsId);
				if (!ship.Success)
					throw new UserFacingException($"無法計算運費：{ship.Message}");
				shippingFee = ship.ShippingFee;
			}

			// === 優惠 ===
			decimal discount = 0;
			string? appliedCouponCode = null;

			// 優惠券要會員自己持有、而且還沒用過；訪客或沒有這張券的一律不折扣
			var ownsCoupon = false;
			if (!string.IsNullOrWhiteSpace(couponCode) && userNumberId.HasValue)
			{
				var code = couponCode.Trim();
				ownsCoupon = await (from w in _context.UserCouponWallets
									  join c in _context.MktCoupons on w.CouponId equals c.CouponId
									  where w.UserNumberId == userNumberId.Value
											&& w.Status == "unuse"
											&& c.CouponCode == code
									  select w.CouponWalletId).AnyAsync();
			}

			if (ownsCoupon)
			{
				// 直接呼叫 MKT 的試算服務（不走 HTTP，部署位址改變不影響折扣）
				var promo = await _promotionService.CalculatePromotionAsync(new PromotionCalculateRequestDto
				{
					UserNumberId = userNumberId!.Value,
					Subtotal = subtotal,
					CouponId = couponCode!.Trim()
				});

				if (promo.Success && promo.Data != null)
				{
					discount = promo.Data.TotalDiscount;
					if (discount > 0)
						appliedCouponCode = couponCode.Trim();
				}
			}

			// 折扣最多折到商品小計為止，總額不會變負數
			discount = Math.Min(Math.Max(discount, 0), subtotal);
			var total = subtotal + shippingFee - discount;

			return new CalculationResult
			{
				Subtotal = subtotal,
				ShippingFee = shippingFee,
				Discount = discount,
				Total = total,
				AppliedCouponCode = appliedCouponCode,
				FreeShippingThreshold = 1500,
				NeedMoreForFreeShipping = subtotal < 1500 ? 1500 - subtotal : 0
			};
		}

    }
}