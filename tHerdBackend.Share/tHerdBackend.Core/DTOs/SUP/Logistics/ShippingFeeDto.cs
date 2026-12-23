namespace tHerdBackend.Core.DTOs.SUP.Logistics
{
	public class ShippingFeeDto
	{

		public class ShippingFeeRequestDto
		{
			public int SkuId { get; set; }
			public int Qty { get; set; }
			public int LogisticsId { get; set; }
		}

		public class ShippingFeeResponseDto
		{
			public bool Success { get; set; }
			public string Message { get; set; }
			public object Data { get; set; }
		}

		/// <summary>訂單運費計算結果（多品項：每個品項重量 × 數量加總）</summary>
		public class OrderShippingFeeResult
		{
			public bool Success { get; set; }
			public string Message { get; set; } = "";
			public decimal TotalWeight { get; set; }
			public decimal ShippingFee { get; set; }
		}

	}
}
