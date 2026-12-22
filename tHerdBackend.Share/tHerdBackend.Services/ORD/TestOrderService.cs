using System.Globalization;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.ORD
{
	public class TestOrderService : ITestOrderService
	{
		private const int SampleCount = 4;

		private readonly tHerdDBContext _db;
		private readonly IOrderCalculationService _calculation;
		private readonly IStockService _stock;

		public TestOrderService(tHerdDBContext db, IOrderCalculationService calculation, IStockService stock)
		{
			_db = db;
			_calculation = calculation;
			_stock = stock;
		}

		public async Task<List<TestCartItemDto>> GetSampleCartAsync(CancellationToken ct = default)
		{
			var today = TaiwanTime.Today;
			return await _db.ProdProductSkus.AsNoTracking()
				.Where(s => s.IsActive && s.Product.IsPublished && s.StockQty > 0 && s.UnitPrice > 0)
				.Select(s => new
				{
					Sku = s,
					s.Product.ProductName,
					InBatches = s.SupStockBatches.Where(b => b.ExpireDate == null || b.ExpireDate >= today).Sum(b => b.Qty)
				})
				.Where(x => x.InBatches > 0)
				.OrderBy(x => x.Sku.SkuId)
				.Take(SampleCount)
				.Select(x => new TestCartItemDto(x.Sku.SkuId, x.ProductName, x.Sku.SpecCode, x.Sku.UnitPrice!.Value,
					x.Sku.SalePrice > 0 ? x.Sku.SalePrice.Value : x.Sku.UnitPrice.Value,
					x.InBatches < x.Sku.StockQty ? x.InBatches : x.Sku.StockQty))
				.ToListAsync(ct);
		}

		public Task<TestOrderResultDto> CreateAsync(List<TestCheckoutItemDto> items, int userId, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				if (items.Count == 0) throw new UserFacingException("購物車是空的");

				var skuIds = items.Select(i => i.SkuId).ToList();
				var productIds = await _db.ProdProductSkus.Where(s => skuIds.Contains(s.SkuId) && s.IsActive)
					.ToDictionaryAsync(s => s.SkuId, s => s.ProductId, ct);
				if (skuIds.Any(id => !productIds.ContainsKey(id))) throw new UserFacingException("有商品已經停用，請重新整理頁面");

				var paymentConfigId = await _db.OrdPaymentConfigs.OrderBy(p => p.PaymentConfigId).Select(p => (int?)p.PaymentConfigId).FirstOrDefaultAsync(ct)
					?? throw new UserFacingException("還沒有設定付款方式，不能建立訂單");

				// 單價與運費和前台結帳用同一支計算
				var priced = items.Select(i => new OrderItemDto { SkuId = i.SkuId, Quantity = i.Quantity }).ToList();
				var amount = await _calculation.CalculateAsync(userId, priced, couponCode: null);

				var now = TaiwanTime.Now;
				var order = new OrdOrder
				{
					OrderNo = now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + now.ToString("HHmmssfff", CultureInfo.InvariantCulture)[^7..],
					UserNumberId = userId,
					OrderStatusId = OrderStatuses.Pending,
					PaymentStatus = PaymentStatuses.Pending,
					ShippingStatusId = ShippingStatuses.Unshipped,
					Subtotal = amount.Subtotal,
					DiscountTotal = amount.Discount,
					ShippingFee = amount.ShippingFee,
					PaymentConfigId = paymentConfigId,
					ReceiverName = "測試收件人",
					ReceiverPhone = "0900000000",
					ReceiverAddress = "測試地址",
					IsVisibleToMember = true,
					CreatedDate = now,
					OrdOrderItems = priced.Select(i => new OrdOrderItem { ProductId = productIds[i.SkuId], SkuId = i.SkuId, UnitPrice = i.SalePrice, Qty = i.Quantity }).ToList()
				};
				_db.OrdOrders.Add(order);
				await _db.SaveChangesAsync(ct);

				foreach (var item in order.OrdOrderItems)
				{
					await _stock.SellAsync(item.OrderItemId, item.SkuId, item.Qty, userId, $"訂單編號：{order.OrderNo}", ct);
				}
				return new TestOrderResultDto(order.OrderNo, amount.Subtotal, amount.ShippingFee, amount.Total);
			}, ct);
	}
}
