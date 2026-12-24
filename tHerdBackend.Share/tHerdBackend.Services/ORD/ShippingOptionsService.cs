using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.DTOs.SUP.Logistics;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.SUP;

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

		public async Task<List<ShippingOptionDto>> ListAsync(CancellationToken ct = default)
		{
			var ids = _settings.CheckoutLogisticsIds.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
				.Select(id => int.Parse(id, CultureInfo.InvariantCulture)).ToList();
			var logistics = await _db.SupLogistics.AsNoTracking().Include(l => l.SupLogisticsRates)
				.Where(l => ids.Contains(l.LogisticsId) && l.IsActive)
				.OrderBy(l => l.LogisticsId)
				.ToListAsync(ct);
			return logistics.ConvertAll(l => new ShippingOptionDto
			{
				LogisticsId = l.LogisticsId,
				LogisticsName = l.LogisticsName,
				ShippingMethod = l.ShippingMethod,
				Rates = l.SupLogisticsRates.ToShippingRates()
			});
		}
	}
}
