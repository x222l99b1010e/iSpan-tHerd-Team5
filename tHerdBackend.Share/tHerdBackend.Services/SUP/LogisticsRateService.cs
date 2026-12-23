using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Infra.Repository.SUP;

namespace tHerdBackend.Services.SUP
{
	public class LogisticsRateService : ILogisticsRateService
	{
		private readonly IShippingFeeRepository _repo;

		public LogisticsRateService(IShippingFeeRepository repo) => _repo = repo;

		public async Task<(decimal Fee, string? Error)> GetFeeAsync(decimal totalKilograms, int logisticsId, CancellationToken ct = default)
		{
			var rate = await _repo.GetRateAsync(Math.Max(totalKilograms, 0), logisticsId, ct);
			if (rate is not { LogisticsIsActive: true }) return (0, "這種配送方式目前不能使用，請改選其他的");
			return rate.ShippingFee is { } fee ? (fee, null) : (0, "商品太重，這種配送方式不能寄送，請改選其他的或分次購買");
		}
	}
}
