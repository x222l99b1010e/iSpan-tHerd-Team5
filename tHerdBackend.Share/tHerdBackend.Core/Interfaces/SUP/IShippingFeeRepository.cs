using System.Data;

namespace tHerdBackend.Infra.Repository.SUP
{
	public interface IShippingFeeRepository
	{
		// 依總重查費率（上限 >= 總重中上限最小的一段）
		Task<ShippingRateLookup?> GetRateAsync(decimal totalWeight, int logisticsId, CancellationToken ct = default);

		// 一次查多個 SKU 的商品重量（公斤）
		Task<Dictionary<int, decimal>> GetSkuWeightsAsync(IReadOnlyCollection<int> skuIds, CancellationToken ct = default);

		// 檢查物流商是否存在
		Task<bool> LogisticsExistsAsync(int logisticsId, CancellationToken ct = default);
	}

	public class ShippingRateLookup
	{
		public bool LogisticsIsActive { get; set; }
		public decimal? ShippingFee { get; set; }
	}
}
