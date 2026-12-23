namespace tHerdBackend.Core.DTOs.CNT
{
	/// <summary>LINE Pay 付款回呼的處理結果</summary>
	public enum PurchaseConfirmResult
	{
		/// <summary>向 LINE Pay 確認成功，已標記為已付款</summary>
		Paid = 0,

		/// <summary>早就是已付款（重新整理回呼網址等情況），沒有再呼叫金流</summary>
		AlreadyPaid = 1,

		/// <summary>找不到這筆購買紀錄</summary>
		NotFound = 2,

		/// <summary>網址上的交易編號和建立付款時記下的不一樣（偽造或過期的回呼）</summary>
		TransactionMismatch = 3,

		/// <summary>LINE Pay 回覆付款不成立</summary>
		GatewayRejected = 4,

		/// <summary>連不上 LINE Pay 或回應格式不對；購買紀錄維持待付款，可以重新整理回呼網址再確認</summary>
		GatewayError = 5
	}

	/// <summary>付款回呼的結果與對應的文章編號（導回前台文章頁用）</summary>
	public class PurchaseConfirmOutcome
	{
		public PurchaseConfirmResult Result { get; set; }

		/// <summary>找不到購買紀錄時為 0</summary>
		public int PageId { get; set; }
	}
}
