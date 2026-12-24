using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.SUP.Logistics;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.SUP
{
	public class LogisticsRateService : ILogisticsRateService
	{
		private readonly tHerdDBContext _db;

		public LogisticsRateService(tHerdDBContext db) => _db = db;

		public async Task<(decimal Fee, string? Error)> GetFeeAsync(decimal totalKilograms, int logisticsId, CancellationToken ct = default)
		{
			var logistics = await _db.SupLogistics.AsNoTracking().Include(l => l.SupLogisticsRates).FirstOrDefaultAsync(l => l.LogisticsId == logisticsId, ct);
			if (logistics is not { IsActive: true }) return (0, "這種配送方式目前不能使用，請改選其他的");
			return ShippingRateDto.FeeFor(logistics.SupLogisticsRates.ToShippingRates(), totalKilograms) is { } fee
				? (fee, null)
				: (0, $"商品共 {totalKilograms:0.##} 公斤，這種配送方式不能寄送，請改選其他的或分次購買");
		}
	}
}
