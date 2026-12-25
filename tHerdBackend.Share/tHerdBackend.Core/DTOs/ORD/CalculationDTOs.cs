using tHerdBackend.Core.DTOs.MKT;

namespace tHerdBackend.Core.DTOs.ORD
{
	/// <summary>要買的一項商品。單價一律由後端查，不收前端給的</summary>
	public class OrderItemDto
	{
		public int SkuId { get; set; }
		public int Quantity { get; set; }
	}

	/// <summary>訂單金額試算的結果。購物車顯示的、訂單存的、送綠界的都是這一份</summary>
	public class CalculationResult
	{
		public List<PricedItem> Items { get; set; } = [];

		public decimal Subtotal { get; set; }

		/// <summary>這次用的折扣：品牌折扣和優惠券只用一種，取折比較多的</summary>
		public decimal Discount { get; set; }

		/// <summary>有用到的品牌折扣；改用優惠券時是空的</summary>
		public List<BrandDiscountLine> BrandDiscounts { get; set; } = [];

		/// <summary>有用到的優惠券；品牌折扣比較划算時是 null，券會留著</summary>
		public CouponOfferDto? Coupon { get; set; }

		/// <summary>有輸入優惠券卻沒用到的原因</summary>
		public string? CouponMessage { get; set; }

		/// <summary>輸入的優惠券不能用，不可以默默照原價成立訂單</summary>
		public bool IsCouponInvalid { get; set; }

		public decimal ShippingFee { get; set; }

		/// <summary>這種配送方式不能寄的原因，這時不能結帳。滿額免運的訂單也會有</summary>
		public string? ShippingError { get; set; }

		public decimal Total => Subtotal - Discount + ShippingFee;

		public decimal FreeShippingThreshold { get; set; }
		public decimal NeedMoreForFreeShipping => Math.Max(FreeShippingThreshold - Subtotal, 0);

		/// <summary>手上所有的券用在這次購物車的結果</summary>
		public List<CouponOfferDto> CouponOffers { get; set; } = [];
	}

	public record PricedItem(int SkuId, int ProductId, string ProductName, int BrandId, int Quantity, decimal Price, string? Problem);

	/// <summary>一個品牌折掉的金額。Rate 0.8 是 8 折</summary>
	public record BrandDiscountLine(int BrandId, string BrandName, decimal Rate, decimal Amount);
}
