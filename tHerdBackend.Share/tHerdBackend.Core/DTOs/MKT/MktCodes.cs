namespace tHerdBackend.Core.DTOs.MKT
{
	/// <summary>
	/// 活動、優惠券、廣告的狀態與類型代碼（SYS_Code MKT/01～03）。
	/// 狀態和 IsActive 是同一件事，後台存檔時一起寫，不分開設定
	/// </summary>
	public static class MktCodes
	{
		public const string CampaignType = "cad";
		public const string CouponRuleType = "pmd";

		public static string CampaignStatus(bool isActive) => isActive ? "cActive" : "cInactive";
		public static string CouponStatus(bool isActive) => isActive ? CouponActive : "pInactive";
		public static string AdStatus(bool isActive) => isActive ? AdActive : "aInactive";

		public const string CouponActive = "pActive";
		public const string AdActive = "aActive";
	}

	/// <summary>廣告種類，決定前台顯示的位置與要填的欄位</summary>
	public static class AdTypes
	{
		public const string Carousel = "Carousel";
		public const string Popup = "Popup";
		public const string Marquee = "Marquee";

		public static readonly IReadOnlyList<(string Value, string Text)> All = [(Carousel, "輪播"), (Popup, "彈窗"), (Marquee, "跑馬燈")];

		public static bool HasImage(string? type) => type is Carousel or Popup;
	}
}
