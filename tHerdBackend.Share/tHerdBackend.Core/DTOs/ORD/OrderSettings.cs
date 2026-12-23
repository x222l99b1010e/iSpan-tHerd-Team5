namespace tHerdBackend.Core.DTOs.ORD
{
	/// <summary>訂單設定（設定檔的 Orders）</summary>
	public class OrderSettings
	{
		/// <summary>下單後幾天還沒付款就自動取消；0 是不自動取消</summary>
		public int UnpaidCancelDays { get; set; } = 3;

		/// <summary>
		/// 前台結帳可以選的物流商編號，逗號分隔。超商店到店、i 郵箱要先選取貨地點，前台還沒有這個步驟，所以不在裡面
		/// </summary>
		public string CheckoutLogisticsIds { get; set; } = "1000,1001,1004";
	}
}
