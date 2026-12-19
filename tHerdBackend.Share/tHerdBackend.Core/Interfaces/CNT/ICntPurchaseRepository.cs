using tHerdBackend.Core.DTOs.CNT;

namespace tHerdBackend.Core.Interfaces.CNT
{
	public interface ICntPurchaseRepository
	{
		/// <summary>
		/// 取得某會員對某篇文章的最新購買紀錄（或 null）
		/// </summary>
		Task<PurchaseSummaryDto?> GetByUserAndPageAsync(
			int userNumberId,
			int pageId,
			CancellationToken ct = default);

		/// <summary>
		/// 取得單筆購買紀錄（含交易編號與會員編號，只給伺服器內部的付款確認用）
		/// </summary>
		Task<CntPurchaseRecord?> GetRecordAsync(
			int purchaseId,
			CancellationToken ct = default);

		/// <summary>
		/// 建立一筆「待付款」的購買紀錄，回傳摘要（含 PurchaseId）
		/// </summary>
		Task<PurchaseSummaryDto> CreateAsync(
			int userNumberId,
			int pageId,
			decimal unitPrice,
			string paymentMethod,
			CancellationToken ct = default);

		/// <summary>
		/// 更新付款結果（例如金流回傳後）。已經是已付款的紀錄不會被改回未付款，也不會再改動。
		/// 回傳 true 表示有更新。
		/// </summary>
		Task<bool> UpdatePaymentAsync(
			int purchaseId,
			bool isPaid,
			string paymentStatus,
			string? gatewayTransactionId,
			CancellationToken ct = default);

		/// <summary>
		/// 會員中心：「我買過的文章」列表
		/// </summary>
		Task<IReadOnlyList<PurchasedArticleDto>> GetPaidByUserAsync(
			int userNumberId,
			CancellationToken ct = default);
	}
}
