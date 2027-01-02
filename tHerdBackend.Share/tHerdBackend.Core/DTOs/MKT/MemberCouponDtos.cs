using tHerdBackend.Core.DTOs.Common;

namespace tHerdBackend.Core.DTOs.MKT
{
	/// <summary>會員看到的一張優惠券</summary>
	public class MemberCouponDto
	{
		public int CouponId { get; set; }
		public string CouponName { get; set; } = "";
		public string CouponCode { get; set; } = "";

		/// <summary>折多少元；用百分比折的券是 null</summary>
		public decimal? DiscountAmount { get; set; }

		/// <summary>折掉百分之幾</summary>
		public decimal? DiscountPercent { get; set; }

		/// <summary>滿多少才能用，0 是沒有門檻</summary>
		public decimal Threshold { get; set; }

		public DateTime? EndDate { get; set; }

		/// <summary>領到之後幾小時內有效，0 是沒有限制</summary>
		public int ValidHours { get; set; }

		/// <summary>已經領到上限</summary>
		public bool IsReceived { get; set; }

		/// <summary>限定哪些會員等級才能領；沒有限定時是空的。領到之後不再限制，券夾不會填</summary>
		public List<string> RankNames { get; set; } = [];
	}

	/// <summary>限定會員等級的券</summary>
	public class RankOfferDto : MemberCouponDto
	{
		public List<string> RankIds { get; set; } = [];
	}

	/// <summary>券夾裡的一張券</summary>
	public class WalletCouponDto : MemberCouponDto
	{
		public int CouponWalletId { get; set; }
		public string State { get; set; } = "";
		public DateTime? UsedDate { get; set; }

		/// <summary>實際的到期時間：活動結束，或領取後的有效時數到了，先到的算</summary>
		public DateTime? ExpireDate { get; set; }

		/// <summary>什麼時候開始可以用；只有還沒開始的券需要顯示</summary>
		public DateTime? StartDate { get; set; }

		/// <summary>還沒到期，但是券被停用了</summary>
		public bool IsDisabled { get; set; }
	}

	/// <summary>券夾的分類</summary>
	public static class WalletStates
	{
		public const string Usable = "usable";
		public const string Used = "used";

		/// <summary>領到了，開始日還沒到</summary>
		public const string Upcoming = "upcoming";

		/// <summary>過期，或是券被停用</summary>
		public const string Expired = "expired";
	}

	public class WalletPageDto(IEnumerable<WalletCouponDto> items, int total, int page, int pageSize) : PagedResult<WalletCouponDto>(items, total, page, pageSize)
	{
		/// <summary>各分類的張數，不受目前選的分類影響</summary>
		public Dictionary<string, int> Counts { get; set; } = [];
	}
}
