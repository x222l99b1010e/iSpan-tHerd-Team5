using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.SUP.Logistics;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.SUP;

namespace tHerdBackend.Services.ORD
{
	/// <summary>結帳可以選的配送方式。購物車、配送資訊頁與運費試算都用這一份</summary>
	public class ShippingOptionsService
	{
		private readonly tHerdDBContext _db;

		public ShippingOptionsService(tHerdDBContext db) => _db = db;

		public async Task<List<ShippingOptionDto>> ListAsync(CancellationToken ct = default)
		{
			var logistics = await Selectable(_db).Include(l => l.SupLogisticsRates).ToListAsync(ct);
			return logistics.ConvertAll(l => new ShippingOptionDto
			{
				LogisticsId = l.LogisticsId,
				LogisticsName = l.LogisticsName,
				ShippingMethod = l.ShippingMethod,
				Rates = l.SupLogisticsRates.ToShippingRates()
			});
		}

		/// <summary>啟用中、後台勾了「前台結帳可以選」的物流商，依編號排</summary>
		internal static IQueryable<SupLogistic> Selectable(tHerdDBContext db)
			=> db.SupLogistics.AsNoTracking()
				.Where(l => l.IsActive && l.IsCheckoutOption)
				.OrderBy(l => l.LogisticsId);
	}
}
