using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Interfaces.CS;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Infra.Repositories.CS
{
	/// <summary>儀表板查詢：只算已付款訂單，依下單日取區間</summary>
	public class DashboardRepository : IDashboardRepository
	{
		private readonly tHerdDBContext _db;

		public DashboardRepository(tHerdDBContext db)
		{
			_db = db;
		}

		private IQueryable<OrdOrder> PaidOrders(DateTime start, DateTime end) => _db.OrdOrders.AsNoTracking()
			.Where(o => o.PaymentStatus == PaymentStatuses.Paid && o.CreatedDate >= start && o.CreatedDate < end);

		private IQueryable<OrdOrderItem> PaidItems(DateTime start, DateTime end) => _db.OrdOrderItems.AsNoTracking()
			.Where(i => i.Order.PaymentStatus == PaymentStatuses.Paid && i.Order.CreatedDate >= start && i.Order.CreatedDate < end);

		public Task<List<DashboardDailyDto>> GetDailyAsync(DateTime start, DateTime end) =>
			PaidOrders(start, end)
				.GroupBy(o => o.CreatedDate.Date)
				.Select(g => new DashboardDailyDto
				{
					Date = g.Key,
					Revenue = g.Sum(o => o.Subtotal - o.DiscountTotal + o.ShippingFee),
					Orders = g.Count()
				})
				.ToListAsync();

		public Task<int> GetUnitsAsync(DateTime start, DateTime end) =>
			PaidItems(start, end).SumAsync(i => i.Qty);

		public async Task<List<DashboardProductSalesDto>> GetProductSalesAsync(DateTime start, DateTime end)
		{
			var sales = await PaidItems(start, end)
				.GroupBy(i => i.ProductId)
				.Select(g => new { ProductId = g.Key, Qty = g.Sum(i => i.Qty), Amount = g.Sum(i => i.UnitPrice * i.Qty) })
				.ToListAsync();

			// 品類取主分類；沒有主分類就取排序最前面的一個
			var ids = sales.Select(s => s.ProductId).ToList();
			var products = await _db.ProdProducts.AsNoTracking()
				.Where(p => ids.Contains(p.ProductId))
				.Select(p => new
				{
					p.ProductId,
					p.ProductCode,
					p.ProductName,
					Category = p.ProdProductTypes
						.OrderByDescending(t => t.IsPrimary)
						.ThenBy(t => t.ProductType.OrderSeq)
						.ThenBy(t => t.ProductType.ProductTypeName)
						.Select(t => new { t.ProductType.ProductTypeCode, t.ProductType.ProductTypeName })
						.FirstOrDefault()
				})
				.ToDictionaryAsync(p => p.ProductId);

			return sales.Where(s => products.ContainsKey(s.ProductId)).Select(s =>
			{
				var product = products[s.ProductId];
				return new DashboardProductSalesDto
				{
					ProductCode = product.ProductCode ?? "",
					ProductName = product.ProductName ?? "",
					CategoryCode = product.Category?.ProductTypeCode,
					CategoryName = product.Category?.ProductTypeName,
					Qty = s.Qty,
					Amount = s.Amount
				};
			}).ToList();
		}

		public Task<List<DashboardMemberDto>> GetTopMembersAsync(DateTime start, DateTime end, int top) =>
			PaidOrders(start, end)
				.GroupBy(o => o.UserNumberId)
				.Select(g => new DashboardMemberDto
				{
					UserNumberId = g.Key,
					Orders = g.Count(),
					Total = g.Sum(o => o.Subtotal - o.DiscountTotal + o.ShippingFee),
					Average = g.Average(o => o.Subtotal - o.DiscountTotal + o.ShippingFee)
				})
				.OrderByDescending(m => m.Total).ThenBy(m => m.UserNumberId)
				.Take(top)
				.ToListAsync();

		public Task<List<DashboardLogisticsDto>> GetLogisticsUsageAsync(DateTime start, DateTime end) =>
			PaidOrders(start, end)
				.GroupBy(o => o.Logistics == null ? "未指定" : o.Logistics.LogisticsName)
				.Select(g => new DashboardLogisticsDto
				{
					Name = g.Key,
					Orders = g.Count(),
					AverageShippingFee = g.Average(o => o.ShippingFee),
					Revenue = g.Sum(o => o.Subtotal - o.DiscountTotal + o.ShippingFee)
				})
				.OrderByDescending(l => l.Orders)
				.ToListAsync();

		public async Task<DashboardIssuesDto> GetIssuesAsync(DateTime expireBefore) => new()
		{
			NegativeStockSkus = await _db.ProdProductSkus.CountAsync(s => s.StockQty < 0),
			// 容許 1 元誤差
			MismatchedInvoices = await _db.OrdInvoices.CountAsync(i =>
				Math.Abs(i.Order.Subtotal - i.Order.DiscountTotal + i.Order.ShippingFee - i.Amount) > 1),
			ExpiringBatches = await _db.SupStockBatches.CountAsync(b =>
				b.ExpireDate < expireBefore && b.Qty > 0 && b.Sku.IsActive)
		};
	}
}
