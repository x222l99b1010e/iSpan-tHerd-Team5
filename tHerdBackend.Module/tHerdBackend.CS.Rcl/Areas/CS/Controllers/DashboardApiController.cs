using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.Interfaces.CS;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.CS.Rcl.Areas.CS.Controllers
{
	/// <summary>後台儀表板的資料來源</summary>
	[ApiController]
	[Area("CS")]
	[Route("api/cs/dashboard")]
	public class DashboardApiController : ControllerBase
	{
		private readonly IDashboardService _service;

		public DashboardApiController(IDashboardService service)
		{
			_service = service;
		}

		[HttpGet("overview")]
		public async Task<IActionResult> Overview(int days = 30, string? compare = null) =>
			Ok(await _service.GetOverviewAsync(days, compare));

		[HttpGet("sales")]
		public async Task<IActionResult> Sales(int days = 30, string? category = null) =>
			Ok(await _service.GetSalesAsync(days, category));

		[HttpGet("members")]
		public async Task<IActionResult> Members(int days = 30) =>
			Ok(await _service.GetTopMembersAsync(days));

		[HttpGet("logistics")]
		public async Task<IActionResult> Logistics(int days = 30) =>
			Ok(await _service.GetLogisticsUsageAsync(days));

		[HttpGet("issues")]
		public async Task<IActionResult> Issues() =>
			Ok(await _service.GetIssuesAsync());

		/// <summary>匯出四張卡片的數字，和畫面上相同</summary>
		[HttpGet("export")]
		public async Task<IActionResult> Export(string? format, int days = 30)
		{
			var (start, end, kpi) = await _service.GetKpiAsync(days);
			(string Name, object Value)[] rows =
			[
				("統計期間", $"{start:yyyy/MM/dd} ~ {end:yyyy/MM/dd}"),
				("營收", kpi.Revenue),
				("訂單數", kpi.Orders),
				("售出數量", kpi.Units),
				("平均客單價", kpi.AverageOrder)
			];
			return this.Export(format, "KPI總表", rows,
				new ExportColumn<(string Name, object Value)>("指標", r => r.Name),
				new ExportColumn<(string Name, object Value)>("數值", r => r.Value));
		}
	}
}
