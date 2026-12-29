using tHerdBackend.Core.DTOs.MKT;

namespace tHerdBackend.Core.DTOs.ORD
{
	/// <summary>購物車的一項商品</summary>
	public class CartItemDto
	{
		public int CartItemId { get; set; }
		public int ProductId { get; set; }
		public int SkuId { get; set; }
		public string ProductName { get; set; } = "";
		public string SkuName { get; set; } = "";
		public string? ImageUrl { get; set; }

		/// <summary>還在賣，可以連到商品頁；已下架的沒有頁面可以看</summary>
		public bool IsOnSale { get; set; }

		/// <summary>劃掉的原價，和商品頁同一個欄位</summary>
		public decimal ListPrice { get; set; }
		public decimal SalePrice { get; set; }
		public int Quantity { get; set; }
		public int StockQty { get; set; }

		/// <summary>不能買的原因；可以買時是 null</summary>
		public string? DisabledReason { get; set; }
		public bool IsValid => DisabledReason == null;
	}

	public class CartDto
	{
		public List<CartItemDto> Items { get; set; } = [];
		public CartAmountDto Amount { get; set; } = new();
		public List<CartLogisticsDto> Logistics { get; set; } = [];
		public int LogisticsId { get; set; }

		/// <summary>會員在黑名單裡、不能結帳時的說明；可以結帳時是 null</summary>
		public string? BlockedMessage { get; set; }
	}

	/// <param name="CanShip">能不能寄購物車現在的總重</param>
	public record CartLogisticsDto(int LogisticsId, string Name, bool CanShip);

	/// <summary>購物車的金額。結帳時用同一支計算，兩邊不會不一樣</summary>
	public class CartAmountDto
	{
		public decimal ListTotal { get; set; }
		public decimal Subtotal { get; set; }
		public decimal Discount { get; set; }
		public List<BrandDiscountLine> BrandDiscounts { get; set; } = [];
		public CouponOfferDto? Coupon { get; set; }
		public string? CouponMessage { get; set; }
		public decimal ShippingFee { get; set; }
		public string? ShippingError { get; set; }
		public decimal Total { get; set; }
		public decimal FreeShippingThreshold { get; set; }
		public decimal NeedMoreForFreeShipping { get; set; }

		/// <summary>改用這張券可以省更多</summary>
		public CouponOfferDto? BetterCoupon { get; set; }

		/// <summary>再買一點就能用、而且比現在省更多的券</summary>
		public CouponOfferDto? NextCoupon { get; set; }
	}

	public class UpdateQtyDto
	{
		public int Qty { get; set; }
	}

	/// <summary>結帳送出的資料。買什麼以伺服器上的購物車為準，畫面上的內容只用來確認客人看到的是最新的</summary>
	public class CheckoutRequest
	{
		public List<OrderItemDto>? CartItems { get; set; }
		public string? ReceiverName { get; set; }
		public string? ReceiverPhone { get; set; }
		public string? ReceiverAddress { get; set; }
		public string? CouponCode { get; set; }
		public int LogisticsId { get; set; }

		/// <summary>畫面上顯示的應付金額</summary>
		public decimal? ExpectedTotal { get; set; }
	}

	public record CheckoutResultDto(string OrderNo, string EcpayFormHtml);

	/// <summary>要成立的訂單。前台結帳與後台的購物車測試頁都用這一份</summary>
	public class OrderDraft
	{
		public required int UserNumberId { get; init; }
		public required IReadOnlyList<OrderItemDto> Items { get; init; }
		public required string ReceiverName { get; init; }
		public required string ReceiverPhone { get; init; }
		public required string ReceiverAddress { get; init; }
		public int? LogisticsId { get; init; }
		public string? CouponCode { get; init; }
		public decimal? ExpectedTotal { get; init; }

		/// <summary>庫存異動紀錄上的人員</summary>
		public required int StockUserId { get; init; }
	}
}
