namespace tHerdBackend.Core.Interfaces.CNT
{
	/// <summary>
	/// 付款確認用的購買紀錄（含交易編號、會員編號）。
	/// 只在伺服器內部使用，不直接回給前端（前端用 PurchaseSummaryDto）。
	/// </summary>
	public class CntPurchaseRecord
	{
		public int PurchaseId { get; set; }
		public int UserNumberId { get; set; }
		public int PageId { get; set; }
		public decimal Amount { get; set; }
		public bool IsPaid { get; set; }
		public string PaymentMethod { get; set; } = "";
		public string PaymentStatus { get; set; } = "";
		public string? GatewayTransactionId { get; set; }
	}
}
