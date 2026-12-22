using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Interfaces.CS;
using tHerdBackend.Core.Utilities;

namespace tHerdBackend.Services.CS
{
	/// <summary>儀表板：決定統計區間，把查詢結果整理成畫面與匯出要的樣子</summary>
	public class DashboardService : IDashboardService
	{
		private const int MaxDays = 366;
		private const int TopCount = 10;
		private const int ExpireWarningDays = 7;

		private const string Uncategorized = "__NULL__";

		private readonly IDashboardRepository _repo;

		public DashboardService(IDashboardRepository repo)
		{
			_repo = repo;
		}

		// 含今天在內往前 days 天；迄日不含
		private static (DateTime Start, DateTime End, int Days) Period(int days)
		{
			days = Math.Clamp(days, 1, MaxDays);
			var end = TaiwanTime.Today.AddDays(1);
			return (end.AddDays(-days), end, days);
		}

		public async Task<DashboardOverviewDto> GetOverviewAsync(int days, string? compare)
		{
			var (start, _, length) = Period(days);
			var current = await GetSeriesAsync(start, length);

			var overview = new DashboardOverviewDto
			{
				Labels = Enumerable.Range(0, length).Select(i => start.AddDays(i).ToString("yyyy-MM-dd")).ToArray(),
				Revenue = current.Revenue,
				Orders = current.Orders,
				Kpi = current.Kpi
			};

			DateTime? previousStart = compare switch
			{
				"last" => start.AddDays(-length),
				"yoy" => start.AddYears(-1),
				_ => null
			};
			if (previousStart is { } from)
			{
				var previous = await GetSeriesAsync(from, length);
				overview.PreviousRevenue = previous.Revenue;
				overview.PreviousOrders = previous.Orders;
				overview.PreviousKpi = previous.Kpi;
			}

			return overview;
		}

		// 逐日數字，沒有訂單的日子補 0；兩個區間都從第 0 天排起，比較時才對得齊
		private async Task<(decimal[] Revenue, int[] Orders, DashboardKpiDto Kpi)> GetSeriesAsync(DateTime start, int days)
		{
			var end = start.AddDays(days);
			var revenue = new decimal[days];
			var orders = new int[days];
			foreach (var day in await _repo.GetDailyAsync(start, end))
			{
				var index = (day.Date - start).Days;
				revenue[index] = day.Revenue;
				orders[index] = day.Orders;
			}

			return (revenue, orders, new DashboardKpiDto
			{
				Revenue = revenue.Sum(),
				Orders = orders.Sum(),
				Units = await _repo.GetUnitsAsync(start, end)
			});
		}

		public async Task<DashboardSalesDto> GetSalesAsync(int days, string? category)
		{
			var (start, end, _) = Period(days);
			var sales = await _repo.GetProductSalesAsync(start, end);

			var listed = string.IsNullOrEmpty(category)
				? sales
				: sales.Where(s => (s.CategoryCode ?? Uncategorized) == category).ToList();
			var listedAmount = listed.Sum(s => s.Amount);

			return new DashboardSalesDto
			{
				Products = listed
					.OrderByDescending(s => s.Amount).ThenBy(s => s.ProductCode)
					.Take(TopCount)
					.Select((s, i) => new DashboardTopProductDto
					{
						Rank = i + 1,
						ProductCode = s.ProductCode,
						ProductName = s.ProductName,
						CategoryName = s.CategoryName ?? "未分類",
						Qty = s.Qty,
						Amount = s.Amount,
						Share = listedAmount == 0 ? 0 : Math.Round(s.Amount / listedAmount * 100, 1)
					})
					.ToList(),
				Categories = sales
					.GroupBy(s => s.CategoryCode ?? Uncategorized)
					.Select(g => new DashboardCategorySalesDto
					{
						Code = g.Key,
						Name = g.First().CategoryName ?? "未分類",
						Amount = g.Sum(s => s.Amount)
					})
					.OrderByDescending(c => c.Amount)
					.ToList()
			};
		}

		public Task<List<DashboardMemberDto>> GetTopMembersAsync(int days)
		{
			var (start, end, _) = Period(days);
			return _repo.GetTopMembersAsync(start, end, TopCount);
		}

		public Task<List<DashboardLogisticsDto>> GetLogisticsUsageAsync(int days)
		{
			var (start, end, _) = Period(days);
			return _repo.GetLogisticsUsageAsync(start, end);
		}

		public async Task<List<string>> GetIssuesAsync()
		{
			var issues = await _repo.GetIssuesAsync(TaiwanTime.Today.AddDays(ExpireWarningDays + 1));
			var messages = new List<string>();
			if (issues.NegativeStockSkus > 0)
				messages.Add($"有 {issues.NegativeStockSkus} 個 SKU 庫存為負數");
			if (issues.MismatchedInvoices > 0)
				messages.Add($"有 {issues.MismatchedInvoices} 張發票金額與訂單金額不符");
			if (issues.ExpiringBatches > 0)
				messages.Add($"有 {issues.ExpiringBatches} 批庫存已過期或 {ExpireWarningDays} 天內到期，商品仍在販售");
			return messages;
		}

		public async Task<(DateTime Start, DateTime End, DashboardKpiDto Kpi)> GetKpiAsync(int days)
		{
			var (start, end, length) = Period(days);
			var series = await GetSeriesAsync(start, length);
			return (start, end.AddDays(-1), series.Kpi);
		}
	}
}
