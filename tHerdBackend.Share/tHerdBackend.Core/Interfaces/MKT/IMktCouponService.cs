using tHerdBackend.Core.DTOs.MKT;

namespace tHerdBackend.Core.Interfaces.MKT
{
	/// <summary>會員領券與券夾。不能領時丟 UserFacingException</summary>
	public interface IMktCouponService
	{
		/// <summary>這位會員可以領的券。已經領到上限的也列出來，標成已領取</summary>
		Task<List<MemberCouponDto>> GetClaimableAsync(int userNumberId, CancellationToken ct = default);

		/// <summary>現在開放領取、有限定會員等級的券</summary>
		Task<List<RankOfferDto>> GetRankOffersAsync(CancellationToken ct = default);

		/// <summary>領券，回傳券的名稱</summary>
		Task<string> ClaimAsync(int userNumberId, int couponId, CancellationToken ct = default);

		/// <summary>領推薦碼的優惠券，回傳券的名稱</summary>
		Task<string> ClaimInviteAsync(int userNumberId, CancellationToken ct = default);

		/// <summary>券夾；state 是 WalletStates，空白是全部</summary>
		Task<WalletPageDto> GetWalletAsync(int userNumberId, string? state, int page, CancellationToken ct = default);
	}
}
