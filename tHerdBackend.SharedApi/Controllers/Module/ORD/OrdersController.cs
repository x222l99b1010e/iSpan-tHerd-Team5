using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.Common;

namespace tHerdBackend.SharedApi.Controllers.Module.ORD
{
	/// <summary>登入會員自己的訂單與退換貨申請</summary>
	[ApiController]
	[Route("api/ord/orders")]
	[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
	public class OrdersController : ControllerBase
	{
		private readonly IMemberOrderService _orders;
		private readonly ICurrentUserService _current;

		public OrdersController(IMemberOrderService orders, ICurrentUserService current)
		{
			_orders = orders;
			_current = current;
		}

		[HttpGet]
		public async Task<IActionResult> GetOrders([FromQuery] int page = 1, CancellationToken ct = default)
			=> Ok(ApiResponse<PagedResult<MemberOrderRowDto>>.Ok(await _orders.GetOrdersAsync(_current.GetRequiredUserNumberId(), page, ct)));

		[HttpGet("{orderId:int}")]
		public async Task<IActionResult> GetOrder(int orderId, CancellationToken ct)
			=> Ok(ApiResponse<MemberOrderDto>.Ok(await _orders.GetOrderAsync(_current.GetRequiredUserNumberId(), orderId, ct)));

		/// <summary>申請退換貨的表單資料；不能申請時回 400 與原因</summary>
		[HttpGet("{orderId:int}/return-form")]
		public async Task<IActionResult> GetReturnForm(int orderId, CancellationToken ct)
			=> Ok(ApiResponse<ReturnFormDto>.Ok(await _orders.GetReturnFormAsync(_current.GetRequiredUserNumberId(), orderId, ct)));

		/// <summary>我的退換貨申請；給 orderId 時只列那一張訂單的</summary>
		[HttpGet("returns")]
		public async Task<IActionResult> GetReturns([FromQuery] int? orderId, [FromQuery] int page = 1, CancellationToken ct = default)
			=> Ok(ApiResponse<PagedResult<MemberReturnDto>>.Ok(await _orders.GetReturnsAsync(_current.GetRequiredUserNumberId(), orderId, page, ct)));

		/// <summary>送出退換貨申請，回傳申請單號</summary>
		[HttpPost("returns")]
		public async Task<IActionResult> CreateReturn([FromBody] ReturnCreateDto dto, CancellationToken ct)
			=> Ok(ApiResponse<string>.Ok(await _orders.CreateReturnAsync(_current.GetRequiredUserNumberId(), dto, ct)));
	}
}
