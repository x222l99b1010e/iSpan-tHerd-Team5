using System.ComponentModel.DataAnnotations;

namespace tHerdBackend.Core.DTOs.ORD
{
	/// <summary>退換貨申請的查詢條件。Tab 是狀態代碼，或 all、todo（待處理：待審核與審核中）</summary>
	public class ReturnFilter
	{
		public const string AllTab = "all";
		public const string TodoTab = "todo";

		public string? Tab { get; set; }
		public string? Keyword { get; set; }
		public string? Type { get; set; }
	}

	public class ReturnRowDto
	{
		public int ReturnRequestId { get; set; }
		public string? RmaId { get; set; }
		public string OrderNo { get; set; } = string.Empty;
		public string? MemberName { get; set; }
		public string TypeText { get; set; } = string.Empty;
		public string ScopeText { get; set; } = string.Empty;
		public string Status { get; set; } = string.Empty;
		public string StatusText { get; set; } = string.Empty;
		public DateTime CreatedDate { get; set; }
	}

	/// <summary>申請明細視窗</summary>
	public class ReturnDetailsDto
	{
		public int ReturnRequestId { get; set; }
		public string? RmaId { get; set; }
		public string RequestType { get; set; } = string.Empty;
		public string TypeText { get; set; } = string.Empty;
		public string ScopeText { get; set; } = string.Empty;

		/// <summary>整筆訂單的申請沒有逐項明細</summary>
		public bool IsWholeOrder { get; set; }

		public string Status { get; set; } = string.Empty;
		public string StatusText { get; set; } = string.Empty;
		public string ReasonText { get; set; } = string.Empty;
		public string? AttachmentUrl { get; set; }
		public DateTime CreatedDate { get; set; }
		public string? Reviewer { get; set; }
		public DateTime? ReviewedDate { get; set; }
		public string? ReviewComment { get; set; }

		/// <summary>核准的處理方式（refund／reship），還沒核准或看不出來時是 null</summary>
		public string? Handling { get; set; }

		public OrderDetailsDto Order { get; set; } = null!;
		public List<ReturnItemRowDto> Items { get; set; } = new();

		/// <summary>退款結案時可以加回庫存的商品；沒有出貨或不是退款時是空的</summary>
		public List<ReturnRestockRowDto> Restock { get; set; } = new();

		/// <summary>補寄中的申請，核准時從哪些批號扣掉庫存</summary>
		public List<ReturnReshipRowDto> Reshipped { get; set; } = new();

		/// <summary>訂單現在的狀態不能核准的原因，只能駁回；可以核准時是 null</summary>
		public string? WhyNotApprove { get; set; }

		public bool CanReview => Status is ReturnStatuses.Pending or ReturnStatuses.Review;
		public bool CanComplete => Status is ReturnStatuses.Refunding or ReturnStatuses.Reshipping;
	}

	public class ReturnItemRowDto
	{
		public int RmaItemId { get; set; }
		public string ProductName { get; set; } = string.Empty;
		public string? SpecCode { get; set; }
		public int OrderedQty { get; set; }
		public int Qty { get; set; }
		public int ApprovedQty { get; set; }

		/// <summary>核可的件數應退多少</summary>
		public decimal RefundAmount { get; set; }

		/// <summary>審核時試算用：核可 0 件、1 件…到申請的件數，各退多少</summary>
		public List<decimal> RefundAmounts { get; set; } = new();

		/// <summary>現在可以出貨的庫存，審核時才有</summary>
		public int? SellableQty { get; set; }
	}

	/// <summary>退回來的一項商品，MaxQty 是最多可以加回庫存的件數</summary>
	public record ReturnRestockRowDto(int OrderItemId, int SkuId, string ProductName, string? SpecCode, int MaxQty);

	/// <summary>補寄的商品從哪個批號出庫</summary>
	public record ReturnReshipRowDto(string ProductName, string? SpecCode, string BatchNumber, int Qty);

	/// <summary>審核表單</summary>
	public class ReturnReviewDto
	{
		public int ReturnRequestId { get; set; }

		public bool Approve { get; set; }

		/// <summary>核准後的處理方式：refund 或 reship</summary>
		public string? Handling { get; set; }

		public List<ReturnReviewItemDto> Items { get; set; } = new();

		[Display(Name = "審核意見")]
		[StringLength(500, ErrorMessage = "審核意見最多 500 字")]
		public string? Comment { get; set; }
	}

	public class ReturnReviewItemDto
	{
		public int RmaItemId { get; set; }

		/// <summary>駁回時不用填，所以由服務檢查</summary>
		public int? ApprovedQty { get; set; }
	}

	/// <summary>結案表單</summary>
	public class ReturnCompleteDto
	{
		public int ReturnRequestId { get; set; }

		public List<ReturnRestockDto> Restock { get; set; } = new();
	}

	/// <summary>檢查過可以再賣、要加回庫存的件數。沒有勾選的商品不會送出件數</summary>
	public class ReturnRestockDto
	{
		public int OrderItemId { get; set; }
		public bool Sellable { get; set; }
		public int? Qty { get; set; }
	}
}
