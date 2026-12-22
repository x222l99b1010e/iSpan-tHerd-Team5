using tHerdBackend.Core.DTOs.SUP.Stock;
using tHerdBackend.Core.Web_Datatables;

namespace tHerdBackend.Core.Interfaces.SUP
{
	/// <summary>後台庫存頁的查詢與備註</summary>
	public interface IStockQueryService
	{
		Task<(int Total, int Filtered, List<StockBatchRowDto> Rows)> GetBatchesAsync(StockBatchFilter filter, ListQuery list, CancellationToken ct = default);

		/// <summary>符合條件的全部資料，順序和清單相同；筆數太多時丟 UserFacingException</summary>
		Task<List<StockBatchRowDto>> GetBatchesForExportAsync(StockBatchFilter filter, ListQuery list, CancellationToken ct = default);
		Task<(int Total, int Filtered, List<StockHistoryRowDto> Rows)> GetHistoryAsync(StockHistoryFilter filter, ListQuery list, CancellationToken ct = default);
		Task<List<StockHistoryRowDto>> GetHistoryForExportAsync(StockHistoryFilter filter, ListQuery list, CancellationToken ct = default);

		Task<StockBatchInfoDto?> GetBatchAsync(int id, CancellationToken ct = default);
		Task<StockHistoryRowDto?> GetHistoryRowAsync(int id, CancellationToken ct = default);

		/// <summary>只改備註，異動時間與人員是當時的紀錄，不會跟著變</summary>
		Task SaveRemarkAsync(StockRemarkDto form, CancellationToken ct = default);

		Task<List<StockBrandDto>> GetBrandsAsync(CancellationToken ct = default);
		Task<List<StockProductDto>> GetProductsAsync(int brandId, CancellationToken ct = default);
		Task<List<StockSkuDto>> GetSkusAsync(int productId, CancellationToken ct = default);
	}
}
