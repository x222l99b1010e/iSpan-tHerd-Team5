using tHerdBackend.Core.DTOs.ORD;

namespace tHerdBackend.Infra.Helpers
{
	/// <summary>
	/// 熱銷商品與熱門品牌的算法：只算已付款訂單的件數，先比近一年，一樣多再比全部。
	/// 只看近一年的話，淡季或剛開站時排行會是空的
	/// </summary>
	public static class SalesRanking
	{
		/// <summary>每個商品賣了幾件，欄位是 ProductId、RecentQty、TotalQty</summary>
		public const string SoldByProduct = @"
	SELECT i.ProductId, SUM(CASE WHEN o.CreatedDate >= @RecentSince THEN i.Qty ELSE 0 END) AS RecentQty, SUM(i.Qty) AS TotalQty
	  FROM ORD_OrderItem i
	  JOIN ORD_Order o ON o.OrderId = i.OrderId
	 WHERE o.PaymentStatus = @PaidStatus
	 GROUP BY i.ProductId";

		public static object Parameters(DateTime now) => new { RecentSince = now.AddYears(-1), PaidStatus = PaymentStatuses.Paid };
	}
}
