using System.Data;

namespace tHerdBackend.Infra.Repository.SUP
{
	public interface IShippingFeeRepository
	{
		// 依總重（公斤）查費率（上限 >= 總重中上限最小的一段）
		Task<ShippingRateLookup?> GetRateAsync(decimal totalWeight, int logisticsId, CancellationToken ct = default);

		// 檢查物流商是否存在
		Task<bool> LogisticsExistsAsync(int logisticsId, CancellationToken ct = default);
	}

	public class ShippingRateLookup
	{
		public bool LogisticsIsActive { get; set; }
		public decimal? ShippingFee { get; set; }
	}
}
