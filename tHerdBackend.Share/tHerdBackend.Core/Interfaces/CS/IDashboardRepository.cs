using tHerdBackend.Core.DTOs.CS;

namespace tHerdBackend.Core.Interfaces.CS
{
	/// <summary>儀表板查詢；區間一律含起日、不含迄日</summary>
	public interface IDashboardRepository
	{
		Task<List<DashboardDailyDto>> GetDailyAsync(DateTime start, DateTime end);
		Task<int> GetUnitsAsync(DateTime start, DateTime end);
		Task<List<DashboardProductSalesDto>> GetProductSalesAsync(DateTime start, DateTime end);
		Task<List<DashboardMemberDto>> GetTopMembersAsync(DateTime start, DateTime end, int top);
		Task<List<DashboardLogisticsDto>> GetLogisticsUsageAsync(DateTime start, DateTime end);
		/// <param name="expireBefore">到期日早於這一天的批次算即期或過期</param>
		Task<DashboardIssuesDto> GetIssuesAsync(DateTime expireBefore);
	}
}
