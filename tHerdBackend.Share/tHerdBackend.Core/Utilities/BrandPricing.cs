namespace tHerdBackend.Core.Utilities
{
	/// <summary>品牌折扣的算法。結帳與退款共用，兩邊才會一致</summary>
	public static class BrandPricing
	{
		/// <summary>打折後一件多少，四捨五入到元。rate 是 0.8 代表 8 折</summary>
		public static decimal UnitPrice(decimal price, decimal rate)
			=> rate is > 0 and < 1 ? Math.Round(price * rate, 0, MidpointRounding.AwayFromZero) : price;
	}
}
