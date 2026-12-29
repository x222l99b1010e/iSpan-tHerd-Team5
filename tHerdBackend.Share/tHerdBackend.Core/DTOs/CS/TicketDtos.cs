using System.ComponentModel.DataAnnotations;

namespace tHerdBackend.Core.DTOs.CS
{
	/// <summary>前台送出的客服表單。是哪個會員只看登入身分</summary>
	public class TicketFormDto
	{
		[Range(1, int.MaxValue, ErrorMessage = "請選擇問題分類")]
		public int CategoryId { get; set; }

		public string? Subject { get; set; }
		public string? Message { get; set; }

		/// <summary>客服回覆寄到這裡</summary>
		public string? Email { get; set; }
	}

	/// <summary>表單送出的結果。圖片沒有存成時工單照樣成立，AttachmentFailed 會是 true</summary>
	public sealed record TicketCreatedDto(int TicketId, bool AttachmentFailed);

	/// <summary>StatusCode 是 TicketCodes 的狀態代碼，畫面用它決定顏色；Status 是顯示的文字</summary>
	public sealed record TicketSummaryDto(int TicketId, string Subject, string CategoryName, int StatusCode, string Status, DateTime CreatedDate, string? LastMessage, bool IsLastFromStaff);

	public class TicketViewDto
	{
		public int TicketId { get; set; }
		public string Subject { get; set; } = "";
		public string CategoryName { get; set; } = "";

		/// <summary>TicketCodes 的狀態代碼，畫面用它決定顏色</summary>
		public int StatusCode { get; set; }
		public string Status { get; set; } = "";
		public DateTime CreatedDate { get; set; }
		public string? ImageUrl { get; set; }
		public bool CanReply { get; set; }
		public List<TicketMessageDto> Messages { get; set; } = [];
	}

	/// <summary>IsStaff 時 Text 是過濾過的 HTML，客人寫的是純文字</summary>
	public sealed record TicketMessageDto(int MessageId, bool IsStaff, string Text, DateTime CreatedDate);

	public class TicketFollowUpDto
	{
		public string? Message { get; set; }
	}
}
