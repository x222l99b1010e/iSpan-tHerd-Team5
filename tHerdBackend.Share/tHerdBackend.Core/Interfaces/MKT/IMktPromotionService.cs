using tHerdBackend.Core.DTOs.MKT;

namespace tHerdBackend.Core.Interfaces.MKT
{
	public interface IMktPromotionService
	{
		/// <summary>會員現在能用的券，折最多的在前；還沒到門檻的排後面，差最少的在前</summary>
		Task<List<CouponOfferDto>> GetOffersAsync(int userNumberId, decimal subtotal, CancellationToken ct = default);

		/// <summary>這個代碼為什麼不能用，給會員看的說明</summary>
		Task<string> ExplainAsync(int userNumberId, string couponCode, CancellationToken ct = default);
	}
}
