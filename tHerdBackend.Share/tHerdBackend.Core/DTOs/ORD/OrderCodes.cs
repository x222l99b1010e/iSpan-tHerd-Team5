namespace tHerdBackend.Core.DTOs.ORD
{
	/// <summary>訂單狀態（SYS_Code ORD/07）</summary>
	public static class OrderStatuses
	{
		public const string CodeId = "07";
		public const string Pending = "pending";
		public const string Confirmed = "confirmed";
		public const string Processing = "processing";
		public const string Completed = "completed";
		public const string Returning = "rmaing";
		public const string Cancelled = "cancelled";

		/// <summary>照處理流程排，畫面的選單用這個順序</summary>
		public static readonly string[] All = [Pending, Confirmed, Processing, Completed, Returning, Cancelled];
	}

	/// <summary>付款狀態（SYS_Code ORD/04）</summary>
	public static class PaymentStatuses
	{
		public const string CodeId = "04";
		public const string Pending = "pending";
		public const string Auth = "auth";
		public const string Paid = "paid";
		public const string Failed = "failed";
		public const string Refunding = "refunding";
		public const string Refunded = "refunded";

		public static readonly string[] All = [Pending, Auth, Paid, Failed, Refunding, Refunded];
	}

	/// <summary>每一筆付款的結果（ORD_Payment.Status），和訂單的付款狀態是兩回事</summary>
	public static class PaymentResults
	{
		public const string Waiting = "pending";
		public const string Success = "success";
		public const string Failed = "failed";
	}

	/// <summary>手動改成已付款時，款項是怎麼收到的</summary>
	public enum ReceivedVia
	{
		/// <summary>綠界已經收款，只是網站漏接通知。之後補到的通知是同一筆錢</summary>
		MissedNotice,

		/// <summary>用綠界以外的方式收款。之後又收到綠界的款項就是多付的</summary>
		Other
	}

	/// <summary>配送狀態（SYS_Code ORD/05）</summary>
	public static class ShippingStatuses
	{
		public const string CodeId = "05";
		public const string Unshipped = "unshipped";
		public const string Pending = "pending";
		public const string Picking = "picking";
		public const string Packed = "packed";
		public const string Shipped = "shipped";
		public const string Shipping = "shipping";
		public const string Delivered = "delivered";
		public const string Returned = "returned";

		public static readonly string[] All = [Unshipped, Pending, Picking, Packed, Shipped, Shipping, Delivered, Returned];

		/// <summary>貨還在倉庫</summary>
		public static readonly string[] BeforeShipment = [Unshipped, Pending, Picking, Packed];
	}

	/// <summary>退換貨申請的狀態（SYS_Code ORD/06）</summary>
	public static class ReturnStatuses
	{
		public const string CodeId = "06";
		public const string Pending = "pending";
		public const string Review = "review";
		public const string Refunding = "refunding";
		public const string Reshipping = "reshipping";
		public const string Done = "done";
		public const string Rejected = "rejected";

		public static readonly string[] All = [Pending, Review, Refunding, Reshipping, Done, Rejected];

		/// <summary>還在處理，同一張訂單不能再申請</summary>
		public static readonly string[] InProcess = [Pending, Review, Refunding, Reshipping];
	}

	/// <summary>退換貨申請的類型（SYS_Code ORD/08）、範圍（10）與原因（09）</summary>
	public static class ReturnCodes
	{
		public const string TypeCodeId = "08";
		public const string Refund = "refund";
		public const string Reship = "reship";

		public const string ReasonCodeId = "09";

		/// <summary>不想要了。商品沒有問題，所以只能退款，不能補寄</summary>
		public const string Unwanted = "unwanted";
		public const string OtherReason = "other";

		public const string ScopeCodeId = "10";
		public const string ScopeOrder = "order";
		public const string ScopeItems = "items";

		// 舊資料的 full、partial 就是現在的 order、items
		private const string LegacyPartial = "partial";

		public static bool IsWholeOrder(string scope)
			=> !scope.Equals(ScopeItems, StringComparison.OrdinalIgnoreCase) && !scope.Equals(LegacyPartial, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>訂單的三種狀態欄位</summary>
	public enum OrderStatusField { Payment, Shipping, Order }

	/// <summary>狀態選項：代碼與中文</summary>
	public record StatusOption(string Value, string Text);

	/// <param name="RefundOnly">選這個原因時只能退款，不能補寄</param>
	public record ReturnReasonOption(string Value, string Text, bool RefundOnly) : StatusOption(Value, Text);
}
