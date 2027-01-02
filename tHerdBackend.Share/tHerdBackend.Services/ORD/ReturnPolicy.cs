using tHerdBackend.Core.DTOs.ORD;

namespace tHerdBackend.Services.ORD
{
	/// <summary>一張訂單能不能申請、核准退換貨。前台的清單、申請表單與後台的審核都用這一份</summary>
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

		/// <summary>不能核准的原因，會員送出申請之後訂單可能被員工改過；可以時回傳 null。駁回不受限制，申請才結得掉</summary>
		public static string? WhyNotApprove(OrderState state)
		{
			if (state.IsCancelled) return "訂單已經取消，不能核准。請寫下原因並駁回";
			if (OrderState.Is(state.Payment, PaymentStatuses.Refunded)) return "訂單已經退款，不能再核准，免得重複退款或多寄一次。請寫下原因並駁回";
			if (OrderState.Is(state.Payment, PaymentStatuses.Refunding))
				return "訂單的付款狀態是退款中，不能核准。款項還沒退的，先到訂單管理把付款狀態改回已付款；已經退了的，請寫下原因並駁回";
			return state.IsPaid ? null : "訂單還沒付款，不能核准。請寫下原因並駁回";
		}
	}
}
