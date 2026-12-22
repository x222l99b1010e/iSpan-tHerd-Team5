using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.Interfaces.CS;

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
	}
}
