using System.ComponentModel.DataAnnotations;

namespace tHerdBackend.Core.DTOs.ORD
{
	/// <summary>購物車測試頁的一項商品</summary>
	public record TestCartItemDto(int SkuId, string ProductName, string? SpecCode, decimal UnitPrice, decimal SalePrice, int AvailableQty);

	public class TestCheckoutItemDto
	{
		public int SkuId { get; set; }

		[Range(1, 999, ErrorMessage = "數量請填 1 到 999")]
		public int Quantity { get; set; }
	}

	public record TestOrderResultDto(string OrderNo, decimal Subtotal, decimal Discount, decimal ShippingFee, decimal Total);
}
