namespace tHerdBackend.Core.DTOs.SUP.Logistics
{
	/// <summary>配送資訊頁與運費試算用</summary>
	public class ShippingInfoDto
	{
		/// <summary>商品小計滿多少免運費</summary>
		public decimal FreeShippingThreshold { get; set; }
		public List<ShippingOptionDto> Options { get; set; } = new();
	}

	/// <summary>結帳可以選的一種配送方式</summary>
	public class ShippingOptionDto
	{
		public int LogisticsId { get; set; }
		public string LogisticsName { get; set; } = "";
		public string ShippingMethod { get; set; } = "";
		public List<ShippingRateDto> Rates { get; set; } = new();
	}

	/// <summary>一段運費。算法和結帳一樣：上限大於等於總重的裡面，取上限最小的那一段</summary>
	/// <param name="WeightMax">公斤；null 是沒有上限</param>
	public record ShippingRateDto(decimal WeightMin, decimal? WeightMax, decimal Fee);
}
