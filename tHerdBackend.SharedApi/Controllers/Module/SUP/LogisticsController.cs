using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.SUP.Logistics;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.ORD;

namespace tHerdBackend.SharedApi.Controllers.Module.SUP
{
	/// <summary>配送方式與運費</summary>
	[ApiController]
	[Route("api/sup/logistics")]
	public class LogisticsController : ControllerBase
	{
		private readonly ShippingOptionsService _shipping;

		public LogisticsController(ShippingOptionsService shipping) => _shipping = shipping;

		/// <summary>結帳可以選的配送方式與各段運費</summary>
		[HttpGet]
		public async Task<ApiResponse<ShippingInfoDto>> Get(CancellationToken ct)
			=> ApiResponse<ShippingInfoDto>.Ok(new ShippingInfoDto
			{
				FreeShippingThreshold = OrderCalculationService.FreeShippingThreshold,
				Options = await _shipping.ListAsync(ct)
			});
	}
}
