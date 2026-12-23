using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.ORD
{
	public class TestOrderService : ITestOrderService
	{
		private const int SampleCount = 4;

		private readonly tHerdDBContext _db;
		private readonly OrderPlacer _placer;

		public TestOrderService(tHerdDBContext db, OrderPlacer placer)
		{
			_db = db;
			_placer = placer;
		}

		public async Task<List<TestCartItemDto>> GetSampleCartAsync(CancellationToken ct = default)
		{
			return await _db.ProdProductSkus.AsNoTracking()
				.SelectSaleInfo(TaiwanTime.Now)
				.Where(s => s.IsOnSale && s.SellableQty > 0)
				.OrderBy(s => s.SkuId)
				.Take(SampleCount)
				.Select(s => new TestCartItemDto(s.SkuId, s.ProductName, s.SpecName, s.UnitPrice, s.Price, s.SellableQty))
				.ToListAsync(ct);
		}

		public async Task<TestOrderResultDto> CreateAsync(List<TestCheckoutItemDto> items, int userId, CancellationToken ct = default)
		{
			var (order, amount) = await _placer.PlaceAsync(new OrderDraft
			{
				UserNumberId = userId,
				Items = items.ConvertAll(i => new OrderItemDto { SkuId = i.SkuId, Quantity = i.Quantity }),
				ReceiverName = "測試收件人",
				ReceiverPhone = "0900000000",
				ReceiverAddress = "測試地址",
				StockUserId = userId
			}, ct);
			return new TestOrderResultDto(order.OrderNo, amount.Subtotal, amount.Discount, amount.ShippingFee, amount.Total);
		}
	}
}
