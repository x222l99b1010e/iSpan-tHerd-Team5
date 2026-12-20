namespace tHerdBackend.Core.DTOs.CS
{
	/// <summary>
	/// 後台工單清單的查詢條件。網址上的值先經 Normalize 收回合法範圍，才拿去查資料庫。
	/// </summary>
	public class TicketQuery
	{
		public const int KeywordMaxLength = 100;
		public const int DefaultPageSize = 10;
		public static readonly int[] PageSizes = { 10, 25, 50, 100 };

		public string? Keyword { get; set; }

		/// <summary>問題分類；0 代表未分類</summary>
		public int? CategoryId { get; set; }

		/// <summary>TicketCodes 的狀態代碼；待處理同時包含舊資料的 0</summary>
		public int? Status { get; set; }

		public DateTime? DateFrom { get; set; }
		public DateTime? DateTo { get; set; }
		public int Page { get; set; } = 1;
		public int PageSize { get; set; } = DefaultPageSize;

		public void Normalize()
		{
			Keyword = Keyword?.Trim();
			if (string.IsNullOrEmpty(Keyword)) Keyword = null;
			else if (Keyword.Length > KeywordMaxLength) Keyword = Keyword[..KeywordMaxLength];

			if (CategoryId < 0) CategoryId = null;
			if (Status is not (TicketCodes.StatusPending or TicketCodes.StatusReplied or TicketCodes.StatusClosed))
				Status = null;

			DateFrom = DateFrom?.Date;
			DateTo = DateTo?.Date;
			// 起訖填反了就對調，畫面上會看到對調後的日期
			if (DateFrom > DateTo) (DateFrom, DateTo) = (DateTo, DateFrom);

			if (Page < 1) Page = 1;
			if (!PageSizes.Contains(PageSize)) PageSize = DefaultPageSize;
		}
	}

	/// <summary>查詢列的問題分類選項</summary>
	public record TicketCategoryOption(int CategoryId, string Name);
}
