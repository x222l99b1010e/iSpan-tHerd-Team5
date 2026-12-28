using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.Common;
using tHerdBackend.SharedApi.Infrastructure;

namespace tHerdBackend.SharedApi.Controllers.Module.ORD
{
	/// <summary>訂單的綠界付款</summary>
	[ApiController]
	[Route("api/ord/payment/ecpay")]
	[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
	public class PaymentController : ControllerBase
	{
		private readonly IOrderPaymentService _payment;
		private readonly ICurrentUserService _current;
		private readonly ILogger<PaymentController> _logger;

		public PaymentController(IOrderPaymentService payment, ICurrentUserService current, ILogger<PaymentController> logger)
		{
			_payment = payment;
			_current = current;
			_logger = logger;
		}

		/// <summary>待付款的訂單再付一次款，回傳綠界付款表單</summary>
		[HttpPost("create")]
		[EnableRateLimiting(RateLimits.Submit)]
		public async Task<IActionResult> Create([FromBody] CreatePaymentRequest request, CancellationToken ct)
			=> Ok(ApiResponse<string>.Ok(await _payment.CreateFormAsync(request.OrderNo?.Trim() ?? "", _current.GetRequiredUserNumberId(), ct)));

		/// <summary>綠界通知付款結果（伺服器對伺服器）。兩個網址都收，設定檔填哪一個都可以</summary>
		[HttpPost("return")]
		[HttpPost("notify")]
		[AllowAnonymous]
		[Consumes("application/x-www-form-urlencoded")]
		public async Task<IActionResult> Notify()
		{
			try
			{
				var form = await Request.ReadFormAsync();
				var fields = form.ToDictionary(f => f.Key, f => f.Value.ToString());
				// 綠界斷線也要處理完，不能因為對方不等了就取消
				return Content(await _payment.HandleNotificationAsync(fields, CancellationToken.None));
			}
			catch (Exception ex)
			{
				// 綠界只看得懂這個格式，收到 0| 開頭會再送一次
				_logger.LogError(ex, "處理綠界付款通知失敗");
				return Content("0|SystemError");
			}
		}
	}

	public class CreatePaymentRequest
	{
		public string? OrderNo { get; set; }
	}
}
