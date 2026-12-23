using tHerdBackend.Core.DTOs.CNT;


namespace tHerdBackend.Core.Interfaces.CNT
{
	public interface ICntPurchaseService
	{
		/// <summary>
		/// 建立或沿用購買紀錄並向金流要付款網址。
		/// 文章不存在、不是付費內容、未發佈、售價沒設定或付款方式不支援時丟出 UserFacingException（訊息可直接顯示）。
		/// </summary>
		Task<PurchaseSummaryDto> CreateOrReusePurchaseAsync(
			int pageId,
			int userNumberId,
			string paymentMethod,
			CancellationToken ct = default);

		Task<IReadOnlyList<PurchasedArticleDto>> GetPurchasedArticlesAsync(
			int userNumberId,
			CancellationToken ct = default);

		/// <summary>
		/// LINE Pay 付款回呼：交易編號必須和建立付款時記下的一致，再向 LINE Pay 確認成功才標記為已付款。
		/// 重複呼叫是安全的（已付款不會再呼叫金流）。
		/// </summary>
		Task<PurchaseConfirmOutcome> ConfirmLinePayAsync(
			int purchaseId,
			string transactionId,
			CancellationToken ct = default);

		/// <summary>
		/// 開發用：不經過金流，把「自己的」待付款紀錄標記為已付款。找不到、不是本人的、已付款都回 false。
		/// 呼叫端要自己限制只能在開發環境使用。
		/// </summary>
		Task<bool> MockPayAsync(
			int purchaseId,
			int userNumberId,
			CancellationToken ct = default);
	}
}
