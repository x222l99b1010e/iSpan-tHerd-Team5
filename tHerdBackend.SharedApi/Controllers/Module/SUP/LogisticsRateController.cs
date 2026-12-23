using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.SUP.Logistics;
using tHerdBackend.Core.ValueObjects;

namespace tHerdBackend.SharedApi.Controllers.Module.SUP
{
	[ApiController]
	[Route("api/[folder]/[controller]")]
	[Authorize]
	public class LogisticsRateController : ControllerBase
	{
		private readonly ILogisticsRateService _service;
		private readonly ILogger<LogisticsRateController> _logger;

		public LogisticsRateController(
			ILogisticsRateService service,
			ILogger<LogisticsRateController> logger)
		{
			_service = service;
			_logger = logger;
		}

		//GET /api/sup/LogisticsRate/bylogistics/{logisticsId}
		/// <summary>
		/// 依物流商ID查詢所有運費率（可匿名）
		/// </summary>
		[HttpGet("bylogistics/{logisticsId}")]
		[AllowAnonymous]
		public async Task<IActionResult> GetByLogisticsId(int logisticsId)
		{
			try
			{
				// 檢查資料庫中是否存在該 logisticsId
				var exists = await _service.CheckLogisticsExistsAsync(logisticsId);
				if (!exists)
				{
					return Ok(ApiResponse<List<LogisticsRateDto>>.Fail("找不到該物流商ID"));
				}

				var rates = await _service.GetByLogisticsIdAsync(logisticsId);

				// 若查不到資料
				if (rates == null || !rates.Any())
				{
					return Ok(ApiResponse<List<LogisticsRateDto>>.Fail("沒有找到該物流商的運費率資料"));
				}
				return Ok(ApiResponse<List<LogisticsRateDto>>.Ok(rates, "查詢成功"));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "運費 API 發生錯誤");
				// 統一回傳失敗格式
				return Ok(ApiResponse<List<LogisticsRateDto>>.Fail("系統錯誤，請稍後再試"));
			}
		}
	}
}
