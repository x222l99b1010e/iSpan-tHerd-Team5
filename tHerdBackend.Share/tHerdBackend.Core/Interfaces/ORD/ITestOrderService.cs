using tHerdBackend.Core.DTOs.ORD;

namespace tHerdBackend.Core.Interfaces.ORD
{
	/// <summary>開發環境用：不經過前台，直接建立一張真的訂單來測試訂單與庫存流程</summary>
	public interface ITestOrderService
	{
		/// <summary>目前可以出貨的幾項商品</summary>
		Task<List<TestCartItemDto>> GetSampleCartAsync(CancellationToken ct = default);

		/// <summary>建立訂單並扣庫存，訂單掛在操作的員工名下</summary>
		Task<TestOrderResultDto> CreateAsync(List<TestCheckoutItemDto> items, int userId, CancellationToken ct = default);
	}
}
