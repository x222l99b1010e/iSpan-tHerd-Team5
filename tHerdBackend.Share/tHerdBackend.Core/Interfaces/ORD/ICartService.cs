using tHerdBackend.Core.DTOs.ORD;

namespace tHerdBackend.Core.Interfaces.ORD
{
	/// <summary>會員的購物車與結帳。不合規定的情況丟 UserFacingException，訊息可以直接給會員看</summary>
	public interface ICartService
	{
		Task<CartDto> GetAsync(int userNumberId, string? couponCode, int? logisticsId, CancellationToken ct = default);
		Task UpdateQtyAsync(int userNumberId, int cartItemId, int qty, CancellationToken ct = default);
		Task RemoveAsync(int userNumberId, int cartItemId, CancellationToken ct = default);

		/// <summary>成立訂單並回傳綠界付款表單</summary>
		Task<CheckoutResultDto> CheckoutAsync(int userNumberId, CheckoutRequest request, CancellationToken ct = default);
	}
}
