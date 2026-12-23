using tHerdBackend.Core.DTOs.ORD;

namespace tHerdBackend.Services.ORD
{
	/// <summary>一張訂單能不能申請退換貨。清單、申請表單與送出時的檢查都用這一份</summary>
	public static class ReturnPolicy
	{
		private const int Days = 7;

		/// <summary>收到的隔天算第 1 天，最後一天整天都可以申請</summary>
		public static DateTime LastDay(DateTime delivered) => delivered.Date.AddDays(Days);

		/// <summary>不能申請的原因；可以時回傳 null</summary>
		public static string? WhyNot(OrderState state, DateTime? delivered, bool hasInProcess, int leftQty, DateTime today)
		{
			if (state.IsCancelled) return "這張訂單已經取消，不能申請退換貨";
			if (OrderState.Is(state.Payment, PaymentStatuses.Refunding) || OrderState.Is(state.Payment, PaymentStatuses.Refunded))
				return "這張訂單已經退款，不能再申請退換貨";
			if (!state.IsPaid) return "這張訂單還沒付款，不能申請退換貨";
			if (state.IsReturned) return "這張訂單的商品已經退回，不能再申請退換貨";
			if (delivered is not { } date)
				return state.IsDelivered ? "這張訂單沒有送達日期，要退換貨請聯絡客服" : "商品送達後才能申請退換貨";
			if (today.Date > LastDay(date)) return $"退換貨期限到 {LastDay(date):yyyy/MM/dd}，已經過了";
			if (hasInProcess) return "這張訂單已經有申請在處理，處理完才能再申請";
			return leftQty > 0 ? null : "這張訂單的商品都已經退過了";
		}
	}
}
