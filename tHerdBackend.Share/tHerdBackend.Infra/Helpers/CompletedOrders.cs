using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Infra.Helpers
{
	public static class CompletedOrders
	{
		/// <summary>
		/// 完成過的訂單：已完成，或完成之後正在處理退換貨。會員等級的累計消費與寫評價用同一個判斷
		/// </summary>
		public static IQueryable<OrdOrder> CompletedOnce(this IQueryable<OrdOrder> orders)
			=> orders.Where(o => o.OrderStatusId == OrderStatuses.Completed
				|| (o.OrderStatusId == OrderStatuses.Returning && o.CompletedDate != null));
	}
}
