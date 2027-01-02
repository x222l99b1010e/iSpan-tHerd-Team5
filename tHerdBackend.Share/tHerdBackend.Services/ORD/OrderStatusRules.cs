using tHerdBackend.Core.DTOs.ORD;

namespace tHerdBackend.Services.ORD
{
	/// <summary>一張訂單目前的三種狀態</summary>
	public record OrderState(string Payment, string Shipping, string Order)
	{
		public bool IsPaid => Is(Payment, PaymentStatuses.Paid);
		public bool IsCancelled => Is(Order, OrderStatuses.Cancelled);
		public bool IsReturned => Is(Shipping, ShippingStatuses.Returned);
		public bool IsDelivered => Is(Shipping, ShippingStatuses.Delivered);
		public bool IsBeforeShipment => ShippingStatuses.BeforeShipment.Contains(Shipping, StringComparer.OrdinalIgnoreCase);

		public string this[OrderStatusField field] => field switch
		{
			OrderStatusField.Payment => Payment,
			OrderStatusField.Shipping => Shipping,
			_ => Order
		};

		public static bool Is(string? value, string code) => string.Equals(value, code, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>訂單狀態可以怎麼轉。只擋前後矛盾的組合，其他照原本可以自由修改</summary>
	public static class OrderStatusRules
	{
		/// <summary>會員還可以付款：待付款或上次付款失敗，而且訂單沒有取消</summary>
		public static bool CanPay(string payment, string order)
			=> (OrderState.Is(payment, PaymentStatuses.Pending) || OrderState.Is(payment, PaymentStatuses.Failed)) && !OrderState.Is(order, OrderStatuses.Cancelled);

		/// <summary>會員可以自己取消：還沒付款也還沒出貨。已授權的款項還會請款，不算沒付款。條件和 OrderAdminService.Unpaid 相同</summary>
		public static bool CanMemberCancel(OrderState now)
			=> CanPay(now.Payment, now.Order) && now.IsBeforeShipment
				&& new[] { OrderStatuses.Pending, OrderStatuses.Confirmed, OrderStatuses.Processing }.Contains(now.Order, StringComparer.OrdinalIgnoreCase);

		/// <summary>不能改的原因；可以改時回傳 null</summary>
		public static string? WhyNot(OrderState now, OrderStatusField field, string to)
		{
			if (OrderState.Is(now[field], to)) return "原本就是這個狀態";
			return field switch
			{
				OrderStatusField.Payment => WhyNotPayment(now, to),
				OrderStatusField.Shipping => WhyNotShipping(now, to),
				_ => WhyNotOrder(now, to)
			};
		}

		public static List<string> Allowed(OrderState now, OrderStatusField field, IEnumerable<string> codes)
			=> codes.Where(code => WhyNot(now, field, code) == null).ToList();

		private static string? WhyNotPayment(OrderState now, string to)
		{
			var refund = to is PaymentStatuses.Refunding or PaymentStatuses.Refunded;
			if (OrderState.Is(now.Payment, PaymentStatuses.Refunded)) return "已經退款，不能再改付款狀態";
			if (OrderState.Is(now.Payment, PaymentStatuses.Refunding))
				return refund || to == PaymentStatuses.Paid ? null : "退款中只能改成已退款，或取消退款改回已付款";
			if (now.IsPaid) return refund ? null : "已經付款，只能改成退款中或已退款";
			if (refund) return "還沒付款，沒有款項可以退";
			return now.IsCancelled && to == PaymentStatuses.Paid ? "訂單已經取消，不能改成已付款" : null;
		}

		private static string? WhyNotShipping(OrderState now, string to)
		{
			if (now.IsCancelled) return "訂單已經取消，不能再改配送狀態";
			if (now.IsReturned) return "商品已經退回，不能再改配送狀態";

			var toBeforeShipment = ShippingStatuses.BeforeShipment.Contains(to);
			if (toBeforeShipment) return now.IsDelivered ? "商品已經送達，不能改回出貨前" : null;
			if (to == ShippingStatuses.Returned) return now.IsBeforeShipment ? "還沒出貨，不會有退回的商品" : null;
			if (now.IsBeforeShipment)
			{
				if (OrderState.Is(now.Payment, PaymentStatuses.Refunding) || OrderState.Is(now.Payment, PaymentStatuses.Refunded))
					return "款項退款中或已經退款，不能出貨";
				if (!now.IsPaid) return "還沒付款，不能出貨";
				return to == ShippingStatuses.Shipped ? null : "要先改成已出貨，才會產生出貨單號";
			}
			return now.IsDelivered && OrderState.Is(now.Order, OrderStatuses.Completed) ? "訂單已經完成，不能改回配送中" : null;
		}

		private static string? WhyNotOrder(OrderState now, string to)
		{
			if (now.IsCancelled) return "訂單已經取消，不能再改";
			return to switch
			{
				OrderStatuses.Cancelled when !now.IsBeforeShipment && !now.IsReturned => "商品已經出貨，等配送狀態改成已退回之後才能取消",
				OrderStatuses.Completed when !now.IsPaid => "還沒付款或已經退款，不能改成已完成",
				OrderStatuses.Completed when !now.IsDelivered => "商品還沒送達，不能改成已完成",
				OrderStatuses.Returning when now.IsBeforeShipment => "商品還沒出貨，不用退貨，請直接取消訂單",
				_ => null
			};
		}
	}
}
