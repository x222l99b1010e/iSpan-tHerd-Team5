using System.ComponentModel.DataAnnotations;

namespace tHerdBackend.Core.DTOs.CS
{
	/// <summary>後台工單清單的查詢條件</summary>
	public class TicketFilter
	{
		public const string Pending = "pending";
		public const string Replied = "replied";
		public const string Closed = "closed";
		public const string All = "all";

		public static readonly IReadOnlyList<(string Value, string Text)> Tabs =
			[(Pending, TicketCodes.StatusText(TicketCodes.StatusPending)), (Replied, TicketCodes.StatusText(TicketCodes.StatusReplied)),
				(Closed, TicketCodes.StatusText(TicketCodes.StatusClosed)), (All, "全部")];

		public string? Tab { get; set; }
		public string? Keyword { get; set; }

		/// <summary>問題分類；0 代表未分類</summary>
		public int? CategoryId { get; set; }

		public DateTime? From { get; set; }
		public DateTime? To { get; set; }
	}

	public class TicketRowDto
	{
		public int TicketId { get; set; }
		public string Subject { get; set; } = string.Empty;
		public string? Category { get; set; }
		public string Customer { get; set; } = string.Empty;
		public string? Email { get; set; }
		public string Priority { get; set; } = string.Empty;

		/// <summary>TicketFilter 的 pending、replied、closed</summary>
		public string Status { get; set; } = string.Empty;

		public bool HasImage { get; set; }
		public DateTime CreatedDate { get; set; }
	}

	/// <summary>工單詳細：基本資料、整串對話與處理紀錄</summary>
	public class TicketDetailsDto
	{
		public int TicketId { get; set; }
		public string Subject { get; set; } = string.Empty;
		public string? Category { get; set; }
		public string Customer { get; set; } = string.Empty;
		public bool IsMember { get; set; }

		/// <summary>回覆會寄到這裡：工單填的信箱，沒有就用會員帳號的</summary>
		public string? Email { get; set; }

		public string Priority { get; set; } = string.Empty;
		public int Status { get; set; }
		public string? ImageUrl { get; set; }
		public DateTime CreatedDate { get; set; }
		public List<TicketConversationDto> Messages { get; set; } = new();
		public List<TicketHistoryRowDto> Histories { get; set; } = new();

		public bool IsClosed => Status == TicketCodes.StatusClosed;
		public int LastMessageId => Messages.Count == 0 ? 0 : Messages.Max(m => m.MessageId);

		/// <summary>有沒有回覆過客戶。系統開單時自動寫的那一則不算</summary>
		public bool HasReply { get; set; }
	}

	public class TicketConversationDto
	{
		public int MessageId { get; set; }
		public bool IsStaff { get; set; }
		public string Sender { get; set; } = string.Empty;

		/// <summary>客戶寫的是純文字；客服回覆是過濾過的 HTML</summary>
		public string Text { get; set; } = string.Empty;

		public DateTime CreatedDate { get; set; }
	}

	public record TicketHistoryRowDto(string Action, string? Note, string Person, DateTime ChangedDate);

	public class TicketReplyDto
	{
		public int TicketId { get; set; }

		/// <summary>打開視窗時最後一則訊息的編號。不一樣代表別人剛回覆過，或這次送了兩次</summary>
		public int LastMessageId { get; set; }

		[Display(Name = "回覆內容")]
		public string? ReplyHtml { get; set; }
	}
}
