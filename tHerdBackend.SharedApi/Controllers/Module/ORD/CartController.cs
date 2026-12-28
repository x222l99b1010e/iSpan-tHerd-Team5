using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.Common;
using tHerdBackend.SharedApi.Infrastructure;

namespace tHerdBackend.SharedApi.Controllers.Module.ORD
{
	/// <summary>會員的購物車與結帳。加入購物車在 ProductsController，訪客也能加</summary>
	[ApiController]
	[Route("api/ord/cart")]
	[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
	public class CartController : ControllerBase
	{
		private readonly ICartService _cart;
		private readonly ICurrentUserService _current;

		public CartController(ICartService cart, ICurrentUserService current)
		{
			_cart = cart;
			_current = current;
		}

		/// <summary>購物車的商品與金額，金額和結帳用同一支計算</summary>
		[HttpGet("get")]
		public async Task<IActionResult> Get([FromQuery] string? couponCode, [FromQuery] int? logisticsId, CancellationToken ct)
			=> Ok(ApiResponse<CartDto>.Ok(await _cart.GetAsync(_current.GetRequiredUserNumberId(), couponCode, logisticsId, ct)));

		[HttpPut("update/{cartItemId:int}")]
		public async Task<IActionResult> UpdateQty(int cartItemId, [FromBody] UpdateQtyDto dto, CancellationToken ct)
		{
			await _cart.UpdateQtyAsync(_current.GetRequiredUserNumberId(), cartItemId, dto.Qty, ct);
			return Ok(ApiResponse<bool>.Ok(true));
		}

		[HttpDelete("remove/{cartItemId:int}")]
		public async Task<IActionResult> Remove(int cartItemId, CancellationToken ct)
		{
			await _cart.RemoveAsync(_current.GetRequiredUserNumberId(), cartItemId, ct);
			return Ok(ApiResponse<bool>.Ok(true));
		}

		/// <summary>成立訂單，回傳綠界付款表單</summary>
		[HttpPost("checkout")]
		[EnableRateLimiting(RateLimits.Submit)]
		public async Task<IActionResult> Checkout([FromBody] CheckoutRequest request, CancellationToken ct)
			=> Ok(ApiResponse<CheckoutResultDto>.Ok(await _cart.CheckoutAsync(_current.GetRequiredUserNumberId(), request, ct)));
	}
}
