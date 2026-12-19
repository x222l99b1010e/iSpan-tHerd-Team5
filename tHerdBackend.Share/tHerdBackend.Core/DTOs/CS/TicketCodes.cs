namespace tHerdBackend.Core.DTOs.CS
{
	/// <summary>
	/// 客服工單的狀態、優先順序、寄件者代碼與欄位限制（前台、後台、寄信共用同一份對照）。
	/// 狀態：建立時 1 待處理，客服回覆後 2 已回覆，3 已結案；0 是舊資料，視同待處理。
	/// </summary>
	public static class TicketCodes
	{
		public const int StatusPending = 1;
		public const int StatusReplied = 2;
		public const int StatusClosed = 3;

		public const int PriorityHigh = 1;
		public const int PriorityNormal = 2;
		public const int PriorityLow = 3;

		public const byte SenderCustomer = 1;
		public const byte SenderStaff = 2;

		public const int SubjectMinLength = 2;
		public const int SubjectMaxLength = 300;
		public const int MessageMinLength = 5;
		public const int MessageMaxLength = 4000;
		public const int ReplyMaxLength = 20000;
		public const int MaxImageBytes = 5 * 1024 * 1024;
		public const int MyTicketsMax = 200;

		public static string StatusText(int status) => status switch
		{
			0 or StatusPending => "待處理",
			StatusReplied => "已回覆",
			StatusClosed => "已結案",
			_ => "未知"
		};

		public static string PriorityText(int priority) => priority switch
		{
			PriorityHigh => "高",
			PriorityLow => "低",
			_ => "中"
		};
	}
}
