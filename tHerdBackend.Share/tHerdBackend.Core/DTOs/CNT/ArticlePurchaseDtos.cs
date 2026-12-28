namespace tHerdBackend.Core.DTOs.CNT
{
	/// <summary>購買文章的付款狀態（CNT_Purchase.PaymentStatus）。只有 Paid 的 IsPaid 是 1</summary>
	public static class PurchaseStatus
	{
		public const string Pending = "PENDING";
		public const string Paid = "PAID";
		public const string Failed = "FAILED";
		public const string Cancelled = "CANCELLED";

		/// <summary>重複扣款，等著退款</summary>
		public const string RefundPending = "REFUND_PENDING";
		public const string Refunded = "REFUNDED";
	}

	/// <summary>開始購買的結果：已經買過，或是要去付款的網址</summary>
	public class StartPurchaseResult
	{
		public bool IsPaid { get; set; }
		public string? PaymentUrl { get; set; }
	}

	/// <summary>一筆購買的付款結果</summary>
	public enum PurchaseOutcome
	{
		Paid,
		/// <summary>會員還沒有在 LINE Pay 同意付款</summary>
		Waiting,
		/// <summary>可能已經扣款，但問不到結果，稍後會自動再確認</summary>
		Pending,
		Failed,
		Cancelled,
		/// <summary>付款途中文章改回草稿、移到回收桶或改成免費，沒有扣款</summary>
		Withdrawn
	}

	/// <summary>會員中心「我購買的文章」的一筆</summary>
	public class PurchasedArticleDto
	{
		public int PurchaseId { get; set; }
		public int PageId { get; set; }
		public string Title { get; set; } = "";
		public string CategoryName { get; set; } = "";
		public decimal UnitPrice { get; set; }
		public DateTime PurchasedDate { get; set; }

		/// <summary>可以點進去看全文。下架了也可以，改回草稿或移到回收桶就不行</summary>
		public bool IsAvailable { get; set; }

		public bool IsArchived { get; set; }
	}
}
