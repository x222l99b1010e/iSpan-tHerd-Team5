using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.DTOs.SUP.Logistics;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.ORD
{
	/// <summary>結帳可以選的配送方式。購物車、配送資訊頁與運費試算都用這一份</summary>
	public class ShippingOptionsService
	{
		private readonly tHerdDBContext _db;
		private readonly OrderSettings _settings;

		public ShippingOptionsService(tHerdDBContext db, IOptions<OrderSettings> settings)
		{
			_db = db;
			_settings = settings.Value;
		}

		public Task<List<ShippingOptionDto>> ListAsync(CancellationToken ct = default)
		{
			var ids = _settings.CheckoutLogisticsIds.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
				.Select(id => int.Parse(id, CultureInfo.InvariantCulture)).ToList();
			return _db.SupLogistics.AsNoTracking()
				.Where(l => ids.Contains(l.LogisticsId) && l.IsActive)
				.OrderBy(l => l.LogisticsId)
				.Select(l => new ShippingOptionDto
				{
					LogisticsId = l.LogisticsId,
					LogisticsName = l.LogisticsName,
					ShippingMethod = l.ShippingMethod,
					Rates = l.SupLogisticsRates.Where(r => r.IsActive)
						.OrderBy(r => r.WeightMin)
						.Select(r => new ShippingRateDto(r.WeightMin, r.WeightMax, r.ShippingFee)).ToList()
				})
				.ToListAsync(ct);
		}
	}
}
