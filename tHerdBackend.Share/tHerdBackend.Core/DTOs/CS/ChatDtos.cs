namespace tHerdBackend.Core.DTOs.CS
{
	public static class ChatCodes
	{
		/// <summary>後台簽給客服的憑證帶有這一項，聊天室只認它，不看角色</summary>
		public const string StaffClaim = "chat_staff";

		public const int MaxMessageLength = 1000;

		public const int ChannelWeb = 1;
		/// <summary>由客服人員回覆的對話</summary>
		public const int StatusLive = 2;
		public const int SenderCustomer = 0;
		public const int SenderStaff = 2;
	}

	public sealed record ChatMessageDto(int MessageId, bool IsStaff, string Text, DateTime CreatedDate);

	/// <summary>客人打開聊天室時拿到的內容</summary>
	public sealed record ChatOpenedDto(bool IsStaffOnline, List<ChatMessageDto> Messages);

	/// <summary>客人送出訊息的結果。Ticket 是訪客回到同一段對話用的憑證，會員沒有</summary>
	public sealed record ChatSentDto(ChatMessageDto Message, string? Ticket);

	/// <summary>客服看到的一段對話。WaitingCount 是最後一次回覆之後，客人又說了幾句</summary>
	public class ChatRoomDto
	{
		public int SessionId { get; set; }
		public int? UserId { get; set; }
		public string Name { get; set; } = "";
		public bool IsOnline { get; set; }
		public int WaitingCount { get; set; }
		public string? LastMessage { get; set; }
		public DateTime LastTime { get; set; }
	}
}
