using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.MKT;
using tHerdBackend.SharedApi.Infrastructure;

namespace tHerdBackend.SharedApi.Controllers.Module.MKT
{
	/// <summary>前台的廣告：首頁輪播、彈出視窗、跑馬燈，以及把最新優惠寄到信箱</summary>
	[ApiController]
	[Route("api/mkt/ads")]
	public class AdController : ControllerBase
	{
		private readonly LiveAdService _ads;
		private readonly OfferMailer _mailer;

		public AdController(LiveAdService ads, OfferMailer mailer)
		{
			_ads = ads;
			_mailer = mailer;
		}

		/// <param name="type">Carousel、Popup 或 Marquee</param>
		[HttpGet]
		public async Task<ApiResponse<List<LiveAdDto>>> List([FromQuery] string? type, CancellationToken ct)
			=> ApiResponse<List<LiveAdDto>>.Ok(await _ads.ListAsync(type, ct));

		[HttpPost("mail-latest")]
		[EnableRateLimiting(RateLimits.Mail)]
		public async Task<ApiResponse<object>> MailLatest([FromBody] MailLatestDto form, CancellationToken ct)
		{
			await _mailer.SendAsync(form.Email, ct);
			return ApiResponse<object>.Ok(null!, "最新優惠寄出中，幾分鐘內會收到");
		}

		public class MailLatestDto
		{
			[Required(ErrorMessage = "請填信箱")]
			[EmailAddress(ErrorMessage = "信箱格式不正確")]
			[StringLength(254, ErrorMessage = "信箱最多 254 個字")]
			public string Email { get; set; } = "";
		}
	}
}
