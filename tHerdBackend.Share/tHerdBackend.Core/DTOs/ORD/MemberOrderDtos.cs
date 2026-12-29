namespace tHerdBackend.Core.DTOs.ORD
{
	/// <summary>會員看到的一張訂單，清單用</summary>
	public class MemberOrderRowDto
	{
		public int OrderId { get; set; }
		public string OrderNo { get; set; } = "";
		public string PaymentStatus { get; set; } = "";
		public string ShippingStatus { get; set; } = "";
		public string OrderStatus { get; set; } = "";
		public decimal TotalAmount { get; set; }
		public DateTime CreatedDate { get; set; }
		public DateTime? DeliveredDate { get; set; }
		public string? TrackingNumber { get; set; }
		public bool CanPay { get; set; }
		public bool CanCancel { get; set; }

		/// <summary>還沒付款的訂單，過了這個時間會自動取消；沒有期限或已經過期是 null</summary>
		public DateTime? PayBefore { get; set; }

		public bool HasReturns { get; set; }
		public bool CanReturn => WhyNoReturn == null;

		/// <summary>不能申請退換貨的原因；可以時是 null</summary>
		public string? WhyNoReturn { get; set; }

		/// <summary>可以申請退換貨的最後一天；還沒送達時是 null</summary>
		public DateTime? ReturnLastDay { get; set; }

		/// <summary>離最後一天還有幾天，當天是 0，過了是負數</summary>
		public int? ReturnDaysLeft { get; set; }
	}

	/// <summary>會員看到的一張訂單，詳情視窗用</summary>
	public class MemberOrderDto : MemberOrderRowDto
	{
		public string ReceiverName { get; set; } = "";
		public string ReceiverPhone { get; set; } = "";
		public string ReceiverAddress { get; set; } = "";
		public string? LogisticsName { get; set; }
		public decimal Subtotal { get; set; }
		public decimal DiscountTotal { get; set; }
		public decimal ShippingFee { get; set; }
		public List<MemberOrderItemDto> Items { get; set; } = [];
	}

	public class MemberOrderItemDto
	{
		public int OrderItemId { get; set; }
		public string ProductName { get; set; } = "";
		public string? SpecName { get; set; }
		public decimal UnitPrice { get; set; }
		public int Qty { get; set; }
	}

	/// <summary>退換貨申請表單要的資料</summary>
	public class ReturnFormDto
	{
		public int OrderId { get; set; }
		public string OrderNo { get; set; } = "";
		public DateTime LastDay { get; set; }

		/// <summary>之前退過一部分的訂單只能選商品，不能整筆退</summary>
		public bool CanWholeOrder { get; set; }

		public IReadOnlyList<StatusOption> Types { get; set; } = [];
		public IReadOnlyList<ReturnReasonOption> Reasons { get; set; } = [];
		public List<ReturnFormItemDto> Items { get; set; } = [];
	}

	public class ReturnFormItemDto
	{
		public int OrderItemId { get; set; }
		public string ProductName { get; set; } = "";
		public string? SpecName { get; set; }
		public int Qty { get; set; }

		/// <summary>還可以申請的件數，已經退過的要扣掉</summary>
		public int MaxQty { get; set; }
	}

	/// <summary>會員送出的退換貨申請</summary>
	public class ReturnCreateDto
	{
		public int OrderId { get; set; }

		/// <summary>refund 退款、reship 補寄</summary>
		public string? Type { get; set; }

		/// <summary>order 整筆、items 選商品</summary>
		public string? Scope { get; set; }

		public string? ReasonCode { get; set; }
		public string? ReasonText { get; set; }
		public List<ReturnCreateItemDto>? Items { get; set; }
	}

	public class ReturnCreateItemDto
	{
		public int OrderItemId { get; set; }
		public int Qty { get; set; }
	}

	/// <summary>會員看到的一張退換貨申請</summary>
	public class MemberReturnDto
	{
		public int ReturnRequestId { get; set; }
		public string RmaId { get; set; } = "";
		public string OrderNo { get; set; } = "";
		public string Type { get; set; } = "";
		public string TypeText { get; set; } = "";
		public bool IsWholeOrder { get; set; }
		public string Status { get; set; } = "";
		public string ReasonText { get; set; } = "";
		public string? ReviewComment { get; set; }
		public DateTime CreatedDate { get; set; }
		public List<MemberReturnItemDto> Items { get; set; } = [];
	}

	public class MemberReturnItemDto
	{
		public string ProductName { get; set; } = "";
		public string? SpecName { get; set; }
		public int Qty { get; set; }

		/// <summary>核准的件數；還沒審核時是 null</summary>
		public int? ApprovedQty { get; set; }
	}
}
