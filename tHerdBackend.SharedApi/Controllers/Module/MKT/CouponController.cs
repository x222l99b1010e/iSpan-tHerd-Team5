using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.Common;

namespace tHerdBackend.SharedApi.Controllers.Module.MKT
{
	/// <summary>登入會員的領券與券夾</summary>
	[ApiController]
	[Route("api/mkt/coupon")]
	[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
	public class CouponController : ControllerBase
	{
		private readonly IMktCouponService _coupons;
		private readonly ICurrentUserService _current;

		public CouponController(IMktCouponService coupons, ICurrentUserService current)
		{
			_coupons = coupons;
			_current = current;
		}

		/// <summary>可以領的券，已經領過的會標出來</summary>
		[HttpGet]
		public async Task<IActionResult> GetClaimable(CancellationToken ct)
			=> Ok(ApiResponse<List<MemberCouponDto>>.Ok(await _coupons.GetClaimableAsync(_current.GetRequiredUserNumberId(), ct)));

		[HttpPost("{couponId:int}/claim")]
		public async Task<IActionResult> Claim(int couponId, CancellationToken ct)
			=> Ok(ApiResponse<string>.Ok(await _coupons.ClaimAsync(_current.GetRequiredUserNumberId(), couponId, ct)));

		/// <summary>領推薦碼的優惠券，註冊時填過推薦碼才能領</summary>
		[HttpPost("invite/claim")]
		public async Task<IActionResult> ClaimInvite(CancellationToken ct)
			=> Ok(ApiResponse<string>.Ok(await _coupons.ClaimInviteAsync(_current.GetRequiredUserNumberId(), ct)));

		/// <summary>券夾；state 是 usable、used 或 expired，沒給是全部</summary>
		[HttpGet("wallet")]
		public async Task<IActionResult> GetWallet([FromQuery] string? state, [FromQuery] int page = 1, CancellationToken ct = default)
			=> Ok(ApiResponse<WalletPageDto>.Ok(await _coupons.GetWalletAsync(_current.GetRequiredUserNumberId(), state, page, ct)));
	}
}
