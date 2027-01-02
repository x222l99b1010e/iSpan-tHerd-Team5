namespace tHerdBackend.Core.DTOs.CS
{
	public static class ChatCodes
	{
		/// <summary>後台簽給客服的憑證帶有這一項，聊天室只認它，不看角色</summary>
		public const string StaffClaim = "chat_staff";

		/// <summary>客服模組的代碼，見系統權限管理</summary>
		public const string ModuleId = "CS";

		public const int MaxMessageLength = 1000;

		/// <summary>後台即時客服清單列出的對話數</summary>
		public const int MaxRooms = 100;

		public const int ChannelWeb = 1;
		/// <summary>由客服人員回覆的對話</summary>
		public const int StatusLive = 2;
		public const int SenderCustomer = 0;
		public const int SenderStaff = 2;
	}

	/// <summary>客人看到的一句話。客服回的只標示「客服」，不給姓名</summary>
	public sealed record ChatMessageDto(int MessageId, bool IsStaff, string Text, DateTime CreatedDate);

	/// <summary>客服看到的一句話，多了是哪位客服回的</summary>
	public sealed record ChatStaffMessageDto(int MessageId, bool IsStaff, string? StaffName, string Text, DateTime CreatedDate)
	{
		public ChatMessageDto ForCustomer() => new(MessageId, IsStaff, Text, CreatedDate);
	}

	/// <summary>客人打開聊天室時拿到的內容</summary>
	public sealed record ChatOpenedDto(bool IsStaffOnline, List<ChatMessageDto> Messages);

	/// <summary>客人送出訊息的結果。Ticket 是訪客回到同一段對話用的憑證，會員沒有</summary>
	public sealed record ChatSentDto(ChatMessageDto Message, string? Ticket);

	/// <summary>客服進入聊天室時拿到的內容。StaffId 是自己的員工編號</summary>
	public sealed record ChatStaffOpenedDto(int StaffId, List<ChatRoomDto> Rooms);

	/// <summary>客服回覆的結果。回覆的人就是處理的人，所以對話也一起更新</summary>
	public sealed record ChatRepliedDto(ChatRoomDto Room, ChatStaffMessageDto Message);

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

		/// <summary>處理這段對話的客服；null 是還沒有人接</summary>
		public int? StaffId { get; set; }
		public string? StaffName { get; set; }
		public bool IsStaffOnline { get; set; }
	}
}
