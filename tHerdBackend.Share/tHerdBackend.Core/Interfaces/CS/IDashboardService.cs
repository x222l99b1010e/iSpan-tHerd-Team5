using tHerdBackend.Core.DTOs.CS;

namespace tHerdBackend.Core.Interfaces.CS
{
	/// <summary>後台儀表板；days 是含今天在內的天數</summary>
	public interface IDashboardService
	{
		/// <param name="compare">last＝對上期、yoy＝對去年同期，其他值不比較</param>
		Task<DashboardOverviewDto> GetOverviewAsync(int days, string? compare);
		/// <param name="category">品類代碼；空白＝全部。只影響商品排行，品類排行一律列出全部</param>
		Task<DashboardSalesDto> GetSalesAsync(int days, string? category);
		Task<List<DashboardMemberDto>> GetTopMembersAsync(int days);
		Task<List<DashboardLogisticsDto>> GetLogisticsUsageAsync(int days);
		Task<List<string>> GetIssuesAsync();
		/// <summary>匯出用：回傳起日、迄日（含）與四個數字</summary>
		Task<(DateTime Start, DateTime End, DashboardKpiDto Kpi)> GetKpiAsync(int days);
	}
}
