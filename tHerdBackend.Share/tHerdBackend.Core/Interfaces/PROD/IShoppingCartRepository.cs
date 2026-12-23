using tHerdBackend.Core.DTOs.PROD.ord;

namespace tHerdBackend.Core.Interfaces.PROD
{
	public interface IShoppingCartRepository
    {
        Task<int> AddShoppingCartAsync(AddToCartDto dto, CancellationToken ct = default);

        /// <summary>登入時把訪客購物車併進會員的：同一個規格數量相加，單項不超過上限</summary>
        Task MergeGuestCartAsync(string sessionId, int userNumberId, CancellationToken ct = default);
        Task<dynamic?> GetCartSummaryAsync(int? userNumberId, string? sessionId, CancellationToken ct = default);
    }
}
