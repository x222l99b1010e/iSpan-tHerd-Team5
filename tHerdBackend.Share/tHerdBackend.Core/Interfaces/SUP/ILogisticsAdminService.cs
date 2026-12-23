using tHerdBackend.Core.DTOs.SUP.Logistics;
using tHerdBackend.Core.Web_Datatables;

namespace tHerdBackend.Core.Interfaces.SUP
{
	/// <summary>後台物流商與運費管理。檢查沒過一律丟 UserFacingException</summary>
	public interface ILogisticsAdminService
	{
		Task<(int Total, int Filtered, List<LogisticsRowDto> Rows)> GetListAsync(ListQuery list, CancellationToken ct = default);
		Task<LogisticsDetailsDto?> GetDetailsAsync(int id, CancellationToken ct = default);
		Task<LogisticsEditDto?> GetForEditAsync(int id, CancellationToken ct = default);
		Task SaveAsync(LogisticsEditDto form, int userId, CancellationToken ct = default);
		Task SetActiveAsync(int id, bool isActive, int userId, CancellationToken ct = default);
		Task DeleteAsync(int id, CancellationToken ct = default);

		Task<List<LogisticsRateRowDto>> GetRatesAsync(int logisticsId, CancellationToken ct = default);

		/// <summary>新增區間的預設值：接在最後一段後面</summary>
		Task<LogisticsRateEditDto> NewRateAsync(int logisticsId, CancellationToken ct = default);

		/// <summary>照這樣新增的話，現有的區間會怎麼變（還沒有存檔）</summary>
		Task<List<string>> PreviewRateAsync(LogisticsRateEditDto form, CancellationToken ct = default);

		Task AddRateAsync(LogisticsRateEditDto form, int userId, CancellationToken ct = default);
		Task SetRateActiveAsync(int rateId, bool isActive, int userId, CancellationToken ct = default);
		Task DeleteRateAsync(int rateId, int userId, CancellationToken ct = default);
	}
}
