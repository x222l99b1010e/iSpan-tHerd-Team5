using tHerdBackend.Core.DTOs.PROD.ord;

namespace tHerdBackend.Core.Interfaces.PROD
{
	public interface IShoppingCartRepository
	{
		/// <summary>加入購物車</summary>
		/// <param name="userNumberId">登入的會員；訪客是 null，只看 dto.SessionId</param>
		Task AddAsync(AddToCartDto dto, int? userNumberId, CancellationToken ct = default);

		/// <summary>登入時把訪客購物車併進會員的：同一個規格數量相加，單項不超過上限</summary>
		Task MergeGuestCartAsync(string sessionId, int userNumberId, CancellationToken ct = default);

		/// <summary>購物車裡一共幾件，選單上的紅點用</summary>
		Task<int> CountAsync(int? userNumberId, string? sessionId, CancellationToken ct = default);
	}
}
