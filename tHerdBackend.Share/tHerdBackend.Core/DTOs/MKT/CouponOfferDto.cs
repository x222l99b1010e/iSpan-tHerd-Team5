namespace tHerdBackend.Core.DTOs.MKT
{
	/// <summary>會員手上一張可以用的券，用在目前的購物車會折多少</summary>
	public class CouponOfferDto
	{
		public int CouponWalletId { get; set; }
		public int CouponId { get; set; }
		public string CouponCode { get; set; } = "";
		public string CouponName { get; set; } = "";

		/// <summary>滿多少才能用，0 是沒有門檻</summary>
		public decimal Threshold { get; set; }

		/// <summary>還差多少到門檻，0 是已經達到</summary>
		public decimal Gap { get; set; }

		/// <summary>折多少。還沒到門檻時是剛好到門檻可以折的金額</summary>
		public decimal DiscountAmount { get; set; }
	}
}
