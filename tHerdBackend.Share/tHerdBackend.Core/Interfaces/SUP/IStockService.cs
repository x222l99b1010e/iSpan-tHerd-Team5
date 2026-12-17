using tHerdBackend.Core.DTOs.SUP.Stock;

namespace tHerdBackend.Core.Interfaces.SUP
{
	public interface IStockService
	{
		/// <summary>
		/// 庫存異動：Purchase/Adjust+ 加到指定批號；Sale/Adjust-/Expire FIFO 扣；Return 退回原出庫批號。
		/// 數量不足、批號不屬於該 SKU、類型與方向不符時回失敗且不異動。
		/// </summary>
		Task<StockAdjustResultDto> AdjustStockAsync(
			int batchId,
			int skuId,
			int changeQty,        // 前端正整數
			bool isAdd,           // 是否增加 (手動調整專用)
			string movementType,  // 異動類型: "Purchase", "Adjust", "Order", etc.
			int reviserId,
			string remark,
			int? orderItemId = null);

		/// <summary>
		/// 調整指定批號（手動調整），增加或減少都只動這個批號。
		/// </summary>
		Task<StockAdjustResultDto> AdjustBatchAsync(
			int batchId,
			int changeQty,
			bool isAdd,
			int reviserId,
			string remark);

		/// <summary>
		/// 建立新批號並入庫（Purchase 或 Adjust+），批號建立與入庫同一個交易。
		/// </summary>
		Task<StockAdjustResultDto> StockInNewBatchAsync(
			int skuId,
			int changeQty,
			string movementType,
			DateTime? manufactureDate,
			int reviserId,
			string remark);



		//Task<StockAdjustResultDto> ReturnStockAsync(
		//	int skuId,
		//	int changeQty,
		//	List<int> batchIds,
		//	int reviserId = 0,
		//	string remark = null);


		//Task<List<SupStockBatchDto>> GetBatchesBySkuAsync(
		//	int skuId, 
		//	bool forDecrease);
	}
}

// [SYS_Code]
// ModuleId CodeId  CodeNo CodeDesc
// ('SUP', '00', '01', N'庫存異動類型'),
// ('SUP', '01', 'Purchase', N'採購入庫'),
// ('SUP', '01', 'Sale', N'銷售出庫'),
// ('SUP', '01', 'Return', N'退貨入庫'),
// ('SUP', '01', 'Expire', N'到期報廢'),
// ('SUP', '01', 'Adjust', N'手動調整'),