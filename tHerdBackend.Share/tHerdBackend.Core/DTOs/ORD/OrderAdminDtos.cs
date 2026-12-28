using System.ComponentModel.DataAnnotations;

namespace tHerdBackend.Core.DTOs.ORD
{
	/// <summary>訂單清單的查詢條件；結束日當天算在內</summary>
	public class OrderFilter
	{
		public string? Keyword { get; set; }
		public string? Payment { get; set; }
		public string? Shipping { get; set; }
		public string? Order { get; set; }
		public DateTime? From { get; set; }
		public DateTime? To { get; set; }
	}

	/// <summary>三種狀態的選項</summary>
	public record OrderStatusOptions(IReadOnlyList<StatusOption> Payment, IReadOnlyList<StatusOption> Shipping, IReadOnlyList<StatusOption> Order);

	/// <summary>一個狀態欄位現在的值，以及可以改成哪些值</summary>
	public record StatusCell(string Value, string Text, IReadOnlyList<string> Allowed);

	public class OrderRowDto
	{
		public int OrderId { get; set; }
		public string OrderNo { get; set; } = string.Empty;
		public string? MemberName { get; set; }
		public StatusCell Payment { get; set; } = null!;
		public StatusCell Shipping { get; set; } = null!;
		public StatusCell Order { get; set; } = null!;
		public decimal Total { get; set; }
		public DateTime CreatedDate { get; set; }
		public bool IsVisibleToMember { get; set; }
	}

	/// <summary>訂單明細視窗與出貨單共用</summary>
	public class OrderDetailsDto
	{
		public int OrderId { get; set; }
		public string OrderNo { get; set; } = string.Empty;
		public string? MemberName { get; set; }
		public string PaymentText { get; set; } = string.Empty;
		public string ShippingText { get; set; } = string.Empty;
		public string OrderText { get; set; } = string.Empty;

		/// <summary>還沒出貨才需要看庫存夠不夠</summary>
		public bool IsBeforeShipment { get; set; }
		public bool IsCancelled { get; set; }

		public string ReceiverName { get; set; } = string.Empty;
		public string ReceiverPhone { get; set; } = string.Empty;
		public string ReceiverAddress { get; set; } = string.Empty;
		public string? ShippingMethod { get; set; }
		public string? TrackingNumber { get; set; }

		public DateTime CreatedDate { get; set; }
		public DateTime? DeliveredDate { get; set; }
		public DateTime? CompletedDate { get; set; }

		public decimal Subtotal { get; set; }
		public decimal DiscountTotal { get; set; }
		public decimal ShippingFee { get; set; }
		public decimal Total => Subtotal - DiscountTotal + ShippingFee;
		public string? CouponName { get; set; }

		public List<OrderItemRowDto> Items { get; set; } = new();
		public List<OrderReturnRefDto> Returns { get; set; } = new();

		/// <summary>付款狀態是已付款</summary>
		public bool IsPaid { get; set; }

		/// <summary>真的收到的每一筆款項，舊的在前。不含失敗、還沒付款與模擬付款</summary>
		public List<ReceiptRowDto> Receipts { get; set; } = new();

		/// <summary>付款狀態的修改紀錄，舊的在前</summary>
		public List<PaymentChangeRowDto> PaymentChanges { get; set; } = new();

		/// <summary>早期匯入的訂單，明細加總可能和訂單小計不同</summary>
		public bool ItemsMatchSubtotal => Items.Sum(i => i.Subtotal) == Subtotal;
	}

	public class OrderItemRowDto
	{
		public string ProductName { get; set; } = string.Empty;
		public string? SpecCode { get; set; }
		public decimal UnitPrice { get; set; }
		public int Qty { get; set; }
		public int StockQty { get; set; }
		public decimal Subtotal => UnitPrice * Qty;
	}

	public record OrderReturnRefDto(int ReturnRequestId, string StatusText);

	/// <summary>收到的一筆款項。TradeNo 是綠界交易編號，用其他方式收款的沒有</summary>
	public record ReceiptRowDto(DateTime ReceivedDate, int Amount, string? TradeNo);

	/// <summary>付款狀態改過一次。By 是修改人員，綠界通知改的是「系統自動」</summary>
	public record PaymentChangeRowDto(DateTime CreatedDate, string FromText, string ToText, string By, string? Reason);

	/// <summary>修改一張訂單的一個狀態。From 是畫面上看到的舊值，和資料庫不同代表已經被別人改過</summary>
	public class OrderStatusChangeDto
	{
		public int OrderId { get; set; }
		public OrderStatusField Field { get; set; }

		[Required(ErrorMessage = "請選擇要改成的狀態")]
		public string To { get; set; } = string.Empty;

		public string From { get; set; } = string.Empty;

		/// <summary>付款狀態改成已付款時一定要填，由服務檢查</summary>
		[StringLength(180, ErrorMessage = "原因最多 180 字")]
		public string? Reason { get; set; }

		/// <summary>還沒付款的訂單改成已付款時一定要選，由服務檢查</summary>
		public ReceivedVia? ReceivedVia { get; set; }
	}

	/// <summary>批次修改狀態</summary>
	public class OrderBulkStatusDto
	{
		public List<int> OrderIds { get; set; } = new();

		public OrderStatusField Field { get; set; } = OrderStatusField.Shipping;

		[Display(Name = "改成")]
		[Required(ErrorMessage = "請選擇要改成的狀態")]
		public string To { get; set; } = string.Empty;
	}

	/// <summary>批次修改的結果。Skipped 是不能改的訂單與原因</summary>
	public record OrderBulkResultDto(int Updated, IReadOnlyList<string> TrackingNumbers, IReadOnlyList<string> Skipped);
}
