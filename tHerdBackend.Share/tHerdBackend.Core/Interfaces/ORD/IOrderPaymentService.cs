namespace tHerdBackend.Core.Interfaces.ORD
{
	public enum MissedPayment
	{
		/// <summary>綠界說沒有付款</summary>
		None,
		/// <summary>已經付款，也照收到通知處理了</summary>
		Found,
		/// <summary>問不到結果</summary>
		Unknown
	}

	/// <summary>訂單的綠界付款：再次付款、付款結果通知，與漏接通知時的補查</summary>
	public interface IOrderPaymentService
	{
		/// <summary>待付款的訂單再付一次款，回傳綠界付款表單。不是本人的訂單、已取消或已付款時丟 UserFacingException</summary>
		Task<string> CreateFormAsync(string orderNo, int userNumberId, CancellationToken ct = default);

		/// <summary>處理綠界的付款結果通知，回傳要回給綠界的內容。1|OK 以外綠界會再送一次</summary>
		Task<string> HandleNotificationAsync(IReadOnlyDictionary<string, string> fields, CancellationToken ct = default);

		/// <summary>向綠界確認一張待付款的訂單是不是其實付過了，只是沒有收到通知</summary>
		Task<MissedPayment> CheckMissedAsync(int orderId, CancellationToken ct = default);
	}
}
