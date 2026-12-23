using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using tHerdBackend.Core.DTOs.SUP.Brand;
using tHerdBackend.Core.DTOs.SUP.Logistics;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.Common;
using tHerdBackend.Services.ORD;
using tHerdBackend.Services.SUP;

namespace tHerdBackend.SharedApi.Controllers.Module.SUP
{
	/// <summary>配送方式與運費；綠界的超商選門市</summary>
	[ApiController]
	[Route("api/sup/logistics")]
	public class LogisticsController : ControllerBase
	{
		private readonly ShippingOptionsService _shipping;
		private readonly IECPayLogisticsService _ecpay;
		private readonly FrontSite _site;
		private readonly ECPayLogisticsConfig _config;

		public LogisticsController(ShippingOptionsService shipping, IECPayLogisticsService ecpay, FrontSite site, IOptions<ECPayLogisticsConfig> config)
		{
			_site = site;
			_shipping = shipping;
			_ecpay = ecpay;
			_config = config.Value;
		}

		/// <summary>結帳可以選的配送方式與各段運費</summary>
		[HttpGet]
		public async Task<ApiResponse<ShippingInfoDto>> Get(CancellationToken ct)
			=> ApiResponse<ShippingInfoDto>.Ok(new ShippingInfoDto
			{
				FreeShippingThreshold = OrderCalculationService.FreeShippingThreshold,
				Options = await _shipping.ListAsync(ct)
			});

		/// <summary>自動送出到綠界電子地圖的表單。購物車還沒有開放超商取貨，開放時由前台呼叫</summary>
		[HttpPost("map")]
		public IActionResult GetMapForm([FromBody] MapRequest request)
		{
			if (!ECPayLogisticsService.AllowedSubTypes.Contains(request.LogisticsSubType)) return BadRequest(ApiResponse<object>.Fail("不支援的物流類型"));
			if (request.Device is not (0 or 1)) return BadRequest(ApiResponse<object>.Fail("裝置類型只能是 0 或 1"));

			var replyUrl = string.IsNullOrWhiteSpace(_config.ServerReplyUrl)
				? $"{Request.Scheme}://{Request.Host}/api/sup/logistics/map-reply"
				: _config.ServerReplyUrl;
			return Content(_ecpay.CreateMapForm(request.LogisticsSubType, request.IsCollection, replyUrl, request.Device), "text/html");
		}

		/// <summary>
		/// 會員在綠界選完門市後，瀏覽器帶著結果送到這裡，再轉回前台。
		/// 內容可以被會員自己改，只用來帶出畫面；網址只認設定檔的，不會被帶去別的網站
		/// </summary>
		[HttpPost("map-reply")]
		[Consumes("application/x-www-form-urlencoded")]
		public IActionResult OnMapReply([FromForm] IFormCollection form)
		{
			var subType = form["LogisticsSubType"].ToString();
			return Redirect(QueryHelpers.AddQueryString(_site.Url("/checkout/callback"), new Dictionary<string, string?>
			{
				["storeId"] = Truncate(form["CVSStoreID"].ToString(), 20),
				["storeName"] = Truncate(form["CVSStoreName"].ToString(), 60),
				["address"] = Truncate(form["CVSAddress"].ToString(), 200),
				["type"] = ECPayLogisticsService.AllowedSubTypes.Contains(subType) ? subType : ""
			}));
		}

		private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

		/// <param name="LogisticsSubType">綠界的物流子類型，例如 UNIMARTC2C、FAMIC2C</param>
		/// <param name="Device">0 是電腦，1 是手機</param>
		public record MapRequest(string LogisticsSubType = "UNIMARTC2C", bool IsCollection = false, int Device = 0);
	}
}
