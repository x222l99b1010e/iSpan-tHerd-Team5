using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using tHerdBackend.Core.DTOs.SUP.Brand;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Services.SUP;
using tHerdBackend.Core.ValueObjects;

namespace tHerdBackend.SharedApi.Controllers.Module.SUP
{
	/// <summary>
	/// 物流商API
	/// </summary>
	[ApiController]
	[Route("api/sup/[controller]")]
	//[Authorize] // 預設授權
	[AllowAnonymous]
	public class LogisticsController : ControllerBase
	{
		private readonly ILogisticsService _service;
		// 注入新的物流綠界服務
		private readonly IECPayLogisticsService _ecpayLogisticsService;
		private readonly ECPayLogisticsConfig _logisticsConfig;
		private readonly ILogger<LogisticsController> _logger;

		public LogisticsController(
			ILogisticsService service,
			IECPayLogisticsService ecpayLogisticsService,
			IOptions<ECPayLogisticsConfig> logisticsConfig,
			ILogger<LogisticsController> logger)
		{
			_service = service;
			_ecpayLogisticsService = ecpayLogisticsService;
			_logisticsConfig = logisticsConfig.Value;
			_logger = logger;
		}

		#region 查物流

		/// <summary>
		/// 取得所有物流商
		/// GET /api/sup/logistics
		/// </summary>
		[HttpGet]
		public async Task<IActionResult> GetAll()
		{
			try
			{
				var list = await _service.GetAllAsync();
				return Ok(ApiResponse<object>.Ok(list, "查詢成功"));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "查詢物流商失敗");
				return Ok(ApiResponse<object>.Fail("系統錯誤，請稍後再試"));
			}
		}

		/// <summary>
		/// 取得所有啟用物流商
		/// GET /api/sup/logistics/active
		/// </summary>
		[HttpGet("active")]
		public async Task<IActionResult> GetActiveLogistics()
		{
			try
			{
				var list = await _service.GetActiveAsync();
				return Ok(ApiResponse<object>.Ok(list, "查詢成功"));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "查詢物流商失敗");
				return Ok(ApiResponse<object>.Fail("系統錯誤，請稍後再試"));
			}
		}

		/// <summary>
		/// 取得單一物流商
		/// GET /api/sup/logistics/{id}
		/// </summary>
		[HttpGet("{id}")]
		public async Task<IActionResult> Get(int id)
		{
			try
			{
				var log = await _service.GetByIdAsync(id);
				if (log == null)
					return Ok(ApiResponse<object>.Fail("找不到該物流商"));
				return Ok(ApiResponse<object>.Ok(log, "查詢成功"));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "查詢物流商失敗");
				return Ok(ApiResponse<object>.Fail("系統錯誤，請稍後再試"));
			}
		}

		#endregion

		#region 物流綠界
		/// <summary>
		/// [前端呼叫] 取得綠界電子地圖跳轉表單 HTML
		/// POST /api/sup/logistics/map
		/// </summary>
		[HttpPost("map")]
		[AllowAnonymous] // 測試時方便，正式上線建議需授權
		public IActionResult GetMapHtml([FromBody] MapRequest request)
		{
			if (request == null)
				return BadRequest("缺少參數");
			if (!ECPayLogisticsService.AllowedSubTypes.Contains(request.LogisticsSubType ?? ""))
				return BadRequest("不支援的物流類型");
			if (request.Device != 0 && request.Device != 1)
				return BadRequest("裝置類型只能是 0 或 1");

			try
			{
				// 綠界選完門市後回傳的 API 網址（需外網可連，本機測試請在設定檔填 ngrok 網址）
				var callbackUrl = string.IsNullOrWhiteSpace(_logisticsConfig.ServerReplyUrl)
					? $"{Request.Scheme}://{Request.Host}/api/sup/logistics/map-reply"
					: _logisticsConfig.ServerReplyUrl;

				var html = _ecpayLogisticsService.CreateMapForm(
					request.LogisticsSubType,
					request.IsCollection,
					callbackUrl,
					request.Device
				);

				// 回傳 HTML 給前端，前端可以直接渲染或放入 iframe
				return Content(html, "text/html");
			}
			catch (ArgumentException ex)
			{
				return BadRequest(ex.Message);
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "建立物流地圖失敗");
				return BadRequest("建立地圖失敗，請稍後再試");
			}
		}

		/// <summary>
		/// [綠界呼叫] 電子地圖選擇完成後的回傳接收點 (Server-to-Server POST)
		/// POST /api/sup/logistics/map-reply
		/// </summary>
		[HttpPost("map-reply")]
		[AllowAnonymous] // 必須允許匿名，因為是綠界 Server 打過來的
		[Consumes("application/x-www-form-urlencoded")] // 重要：明確指定接收 Form 格式
		public IActionResult OnMapReply([FromForm] IFormCollection formData)
		{
			try
			{
				// 將 FormCollection 轉為 Dictionary 方便處理
				var data = formData.ToDictionary(k => k.Key, v => v.Value.ToString());

				// 取得關鍵門市資訊
				var storeId = Truncate(data.GetValueOrDefault("CVSStoreID") ?? "", 20);
				var storeName = Truncate(data.GetValueOrDefault("CVSStoreName") ?? "", 60);
				var address = Truncate(data.GetValueOrDefault("CVSAddress") ?? "", 200);
				var logisticsSubType = data.GetValueOrDefault("LogisticsSubType") ?? "";
				if (!ECPayLogisticsService.AllowedSubTypes.Contains(logisticsSubType))
					logisticsSubType = "";

				// *重要*：此時使用者的瀏覽器停留在這個 POST 請求上。
				// 您必須回傳一個 302 Redirect，把使用者帶回您的前端網站。
				// 這裡示範帶參數回前端 (實際應用可用 Cache/Session 暫存，避免網址過長或洩漏資訊)

				// 前台接收頁面網址由設定檔決定（ECPay:Logistics:FrontendCallbackUrl）
				var frontendCallbackUrl = _logisticsConfig.FrontendCallbackUrl;
				var redirectUrl = $"{frontendCallbackUrl}?storeId={System.Net.WebUtility.UrlEncode(storeId)}&storeName={System.Net.WebUtility.UrlEncode(storeName)}&address={System.Net.WebUtility.UrlEncode(address)}&type={System.Net.WebUtility.UrlEncode(logisticsSubType)}";

				return Redirect(redirectUrl);
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "處理門市回傳失敗");
				return BadRequest("處理門市回傳失敗");
			}
		}

		private static string Truncate(string value, int max)
			=> value.Length <= max ? value : value[..max];

		// DTO for Map Request
		public class MapRequest
		{
			/// <summary>
			/// 物流子類型 (e.g., UNIMARTC2C, FAMIC2C)
			/// </summary>
			public string LogisticsSubType { get; set; } = "UNIMARTC2C";
			public bool IsCollection { get; set; } = false;
			public int Device { get; set; } = 0; // 0:PC, 1:Mobile
		}
	}

	#endregion

}

