using tHerdBackend.Core.DTOs.SUP.Stock;
using tHerdBackend.Core.Exceptions;

namespace tHerdBackend.Core.Interfaces.SUP
{
	/// <summary>
	/// 庫存異動：同時更新批號數量、SKU 庫存並寫一筆異動紀錄，三者在同一個交易。
	/// 數量不夠、超過最大庫存等情況丟 UserFacingException，不做任何異動；
	/// 呼叫端已經開交易時沿用呼叫端的交易。
	/// </summary>
	public interface IStockService
	{
		/// <summary>建立新批號並入庫</summary>
		Task<StockChangeDto> StockInAsync(StockInDto input, int userId, CancellationToken ct = default);

		/// <summary>從 SKU 減少庫存，先到期的批號先扣</summary>
		Task<StockChangeDto> DecreaseAsync(int skuId, int qty, int userId, string? remark, CancellationToken ct = default);

		/// <summary>銷售出庫，先到期的批號先扣，已過期的批號不出貨。不夠時丟 <see cref="StockShortageException"/></summary>
		Task SellAsync(IReadOnlyList<OrderStockLine> lines, int userId, string? remark, CancellationToken ct = default);

		/// <summary>補寄出庫，扣的方式和 SellAsync 相同</summary>
		Task ReshipAsync(IReadOnlyList<OrderStockLine> lines, int userId, string? remark, CancellationToken ct = default);

		/// <summary>
		/// 退貨入庫，數量是檢查過可以再賣的件數。加回的方式和 RestoreUnshippedAsync 相同，
		/// 但當初出貨的批號已經過期時不能加回
		/// </summary>
		Task ReturnAsync(IReadOnlyList<OrderStockLine> lines, int userId, string? remark, CancellationToken ct = default);

		/// <summary>
		/// 取消還沒出貨的訂單，把賣掉的數量加回來。有出庫紀錄的退回原本的批號；
		/// 前台結帳只扣 SKU 庫存、沒有指定批號，那一部分就只加回 SKU 庫存
		/// </summary>
		Task RestoreUnshippedAsync(IReadOnlyList<OrderStockLine> lines, int userId, string? remark, CancellationToken ct = default);

		/// <summary>只調整一個批號：增加、減少或到期報廢</summary>
		Task<StockChangeDto> ChangeBatchAsync(StockBatchMoveDto form, int userId, CancellationToken ct = default);

		/// <summary>整批採購入庫，每列建立一個新批號。任何一列有問題就全部不匯入，並列出每一列的問題</summary>
		Task ImportAsync(IReadOnlyList<StockImportRowDto> rows, int userId, CancellationToken ct = default);
	}
}
