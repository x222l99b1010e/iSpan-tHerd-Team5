using tHerdBackend.Infra.Models;

namespace tHerdBackend.Infra.Helpers
{
	public class WalletCoupon
	{
		public UserCouponWallet Wallet { get; set; } = null!;
		public MktCoupon Coupon { get; set; } = null!;

		/// <summary>這張券現在能不能用。沒有看滿額門檻，門檻要有購物車金額才能判斷</summary>
		public bool IsUsable { get; set; }
	}

	/// <summary>會員券夾裡的券。券夾頁與結帳共用同一份「能不能用」</summary>
	public static class WalletCoupons
	{
		/// <summary>還沒用掉的券，資料庫存的值</summary>
		public const string Unused = "unuse";

		/// <summary>這個時間領的券可以用到什麼時候；沒有期限是 null</summary>
		public static DateTime? ExpireDate(this MktCoupon coupon, DateTime claimed)
		{
			if (coupon.ValidHours <= 0) return coupon.EndDate;
			var hoursUp = claimed.AddHours(coupon.ValidHours);
			return coupon.EndDate < hoursUp ? coupon.EndDate : hoursUp;
		}

		/// <summary>一位會員的券</summary>
		public static IQueryable<WalletCoupon> WalletCouponsOf(this tHerdDBContext db, int userNumberId, DateTime now)
			=> db.AllWalletCoupons(now).Where(x => x.Wallet.UserNumberId == userNumberId);

		/// <summary>所有會員的券</summary>
		public static IQueryable<WalletCoupon> AllWalletCoupons(this tHerdDBContext db, DateTime now)
			=> from w in db.UserCouponWallets
			   join c in db.MktCoupons on w.CouponId equals c.CouponId
			   select new WalletCoupon
			   {
				   Wallet = w,
				   Coupon = c,
				   // LeftQty 是「還能領的張數」，已經領到的人不受影響
				   IsUsable = w.Status == Unused && w.UsedDate == null
					   && c.IsActive && c.Status == "pActive"
					   && c.StartDate <= now && (c.EndDate == null || c.EndDate >= now)
					   && (c.ValidHours <= 0 || w.ClaimedDate.AddHours(c.ValidHours) >= now)
			   };
	}
}
