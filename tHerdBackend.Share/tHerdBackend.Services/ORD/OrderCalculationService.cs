using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.ORD
{
	public interface IOrderCalculationService
	{
		/// <summary>
		/// 試算訂單金額。商品不能賣、優惠券不能用、算不出運費都不會丟例外，原因寫在結果裡，
		/// 購物車照樣顯示得出來；要成立訂單時由 OrderPlacer 擋下
		/// </summary>
		Task<CalculationResult> CalculateAsync(int userNumberId, IReadOnlyList<OrderItemDto> items, string? couponCode, int? logisticsId = null, CancellationToken ct = default);
	}

	public class OrderCalculationService : IOrderCalculationService
	{
		public const decimal FreeShippingThreshold = 1500;

		private readonly tHerdDBContext _db;
		private readonly IMktPromotionService _coupons;
		private readonly ILogisticsRateService _rates;

		public OrderCalculationService(tHerdDBContext db, IMktPromotionService coupons, ILogisticsRateService rates)
		{
			_db = db;
			_coupons = coupons;
			_rates = rates;
		}

		public async Task<CalculationResult> CalculateAsync(int userNumberId, IReadOnlyList<OrderItemDto> items, string? couponCode, int? logisticsId = null, CancellationToken ct = default)
		{
			if (items.Any(i => i.Quantity <= 0)) throw new UserFacingException("數量不正確");

			var skuIds = items.Select(i => i.SkuId).Distinct().ToList();
			var skus = await _db.ProdProductSkus.AsNoTracking()
				.Where(s => skuIds.Contains(s.SkuId))
				.SelectSaleInfo(TaiwanTime.Now)
				.ToDictionaryAsync(s => s.SkuId, ct);

			var result = new CalculationResult { FreeShippingThreshold = FreeShippingThreshold };
			var sellable = new List<(SkuSaleInfo Sku, int Qty)>();
			foreach (var item in items)
			{
				if (!skus.TryGetValue(item.SkuId, out var sku))
				{
					result.Items.Add(new PricedItem(item.SkuId, 0, "", 0, item.Quantity, 0, "商品不存在"));
					continue;
				}
				var problem = sku.WhyNot(item.Quantity);
				result.Items.Add(new PricedItem(sku.SkuId, sku.ProductId, sku.ProductName, sku.BrandId, item.Quantity, sku.Price, problem));
				if (problem == null) sellable.Add((sku, item.Quantity));
			}
			// 不能買的商品不算錢，和畫面上灰掉的項目一致
			if (sellable.Count == 0) return result;

			result.Subtotal = sellable.Sum(x => x.Sku.Price * x.Qty);
			await ApplyDiscountAsync(result, sellable, userNumberId, couponCode?.Trim(), ct);

			// 滿額免運看折扣前的小計。免運的訂單也要檢查這家物流能不能寄
			var (fee, error) = await _rates.GetFeeAsync(SkuSale.Kilograms(sellable), logisticsId ?? await DefaultLogisticsIdAsync(ct), ct);
			result.ShippingFee = result.Subtotal < FreeShippingThreshold ? fee : 0;
			result.ShippingError = error;
			return result;
		}

		// 還沒選配送方式時，用結帳頁列在最前面的那一家試算
		private async Task<int> DefaultLogisticsIdAsync(CancellationToken ct)
			=> await ShippingOptionsService.Selectable(_db).Select(l => l.LogisticsId).FirstOrDefaultAsync(ct);

		/// <summary>品牌折扣和優惠券只用一種，取折比較多的；一樣多時用品牌折扣，把券留給會員</summary>
		private async Task ApplyDiscountAsync(CalculationResult result, List<(SkuSaleInfo Sku, int Qty)> items, int userNumberId, string? couponCode, CancellationToken ct)
		{
			var brands = items.Where(x => x.Sku.BrandRate != null)
				.GroupBy(x => new { x.Sku.BrandId, x.Sku.BrandName, Rate = x.Sku.BrandRate!.Value })
				.Select(g => new BrandDiscountLine(g.Key.BrandId, g.Key.BrandName, g.Key.Rate,
					g.Sum(x => (x.Sku.Price - BrandPricing.UnitPrice(x.Sku.Price, g.Key.Rate)) * x.Qty)))
				.Where(line => line.Amount > 0)
				.OrderByDescending(line => line.Amount)
				.ToList();
			var brandTotal = brands.Sum(line => line.Amount);

			result.CouponOffers = await _coupons.GetOffersAsync(userNumberId, result.Subtotal, ct);
			if (!string.IsNullOrEmpty(couponCode))
			{
				var offer = result.CouponOffers.Find(o => string.Equals(o.CouponCode, couponCode, StringComparison.OrdinalIgnoreCase));
				if (offer == null || offer.Gap > 0)
				{
					result.IsCouponInvalid = true;
					result.CouponMessage = offer == null
						? await _coupons.ExplainAsync(userNumberId, couponCode, ct)
						: $"這張優惠券要滿 {offer.Threshold.ToMoney()} 才能用，還差 {offer.Gap.ToMoney()}";
				}
				else if (offer.DiscountAmount > brandTotal)
				{
					result.Coupon = offer;
					result.Discount = offer.DiscountAmount;
					return;
				}
				else
				{
					result.CouponMessage = "品牌折扣比較划算，這次沒有用到優惠券，券會留著";
				}
			}
			result.BrandDiscounts = brands;
			result.Discount = brandTotal;
		}
	}
}
