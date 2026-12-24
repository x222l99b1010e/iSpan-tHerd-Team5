using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.ORD
{
	/// <summary>付款狀態一律從這裡改，訂單明細才查得到誰改的、為什麼改</summary>
	public static class PaymentStatusHistory
	{
		/// <summary>改付款狀態並留下紀錄，由呼叫端存檔。userId 是 AuditInfoDto.SystemUserId 代表系統自動改的</summary>
		public static void ChangePaymentStatus(this OrdOrder order, string to, int userId, string? reason)
		{
			var now = TaiwanTime.Now;
			order.OrdPaymentStatusHistories.Add(new OrdPaymentStatusHistory
			{
				FromStatus = order.PaymentStatus,
				ToStatus = to,
				Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
				Creator = userId,
				CreatedDate = now
			});
			order.PaymentStatus = to;
			order.RevisedDate = now;
		}
	}
}
