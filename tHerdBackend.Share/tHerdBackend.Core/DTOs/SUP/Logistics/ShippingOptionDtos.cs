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

		/// <summary>連同停用的區間，重量由小到大</summary>
		public List<ShippingRateDto> Rates { get; set; } = new();
	}

	/// <summary>一段運費</summary>
	/// <param name="WeightMax">公斤；null 是沒有上限</param>
	/// <param name="Fee">null 是停用中，這段重量不能寄</param>
	public record ShippingRateDto(decimal WeightMin, decimal? WeightMax, decimal? Fee)
	{
		/// <summary>
		/// 這個總重要多少運費，null 是不能寄。購物車、結帳與後台的影響說明都用這一支，前台的運費試算（LogisticsInfo.vue）有同樣的規則。
		/// 上限大於等於總重的裡面取上限最小的一段，區間之間有空隙（例如 3～3.1 公斤）時算在下一段；那一段停用就不能寄
		/// </summary>
		public static decimal? FeeFor(IEnumerable<ShippingRateDto> rates, decimal kilograms)
			=> rates.Where(r => r.WeightMax == null || r.WeightMax >= kilograms).MinBy(r => r.WeightMax ?? decimal.MaxValue)?.Fee;
	}
}
