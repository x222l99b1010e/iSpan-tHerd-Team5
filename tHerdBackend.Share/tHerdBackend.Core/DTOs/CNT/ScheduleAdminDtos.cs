using System.ComponentModel.DataAnnotations;

namespace tHerdBackend.Core.DTOs.CNT
{
	/// <summary>後台排程清單的查詢條件</summary>
	public class ScheduleFilter
	{
		public const string All = "all";

		public static readonly IReadOnlyList<(string Value, string Text)> Tabs =
			[(ScheduleCodes.Pending, ScheduleCodes.StatusText(ScheduleCodes.Pending)), (ScheduleCodes.Done, ScheduleCodes.StatusText(ScheduleCodes.Done)),
				(ScheduleCodes.Failed, ScheduleCodes.StatusText(ScheduleCodes.Failed)), (All, "全部")];

		public string? Tab { get; set; }
		public string? Keyword { get; set; }
		public string? ActionType { get; set; }
		public DateTime? From { get; set; }
		public DateTime? To { get; set; }
	}

	public class ScheduleRowDto
	{
		public int ScheduleId { get; set; }
		public int PageId { get; set; }
		public string Title { get; set; } = string.Empty;
		public string PageStatus { get; set; } = string.Empty;
		public string ActionType { get; set; } = string.Empty;
		public DateTime ScheduledDate { get; set; }
		public string Status { get; set; } = string.Empty;
		public string? FailReason { get; set; }

		/// <summary>還沒執行的才能改；失敗的可以改時間重排</summary>
		public bool CanEdit => Status is ScheduleCodes.Pending or ScheduleCodes.Failed;
	}

	public class ScheduleEditDto
	{
		/// <summary>0 是新增</summary>
		public int ScheduleId { get; set; }

		public string? Version { get; set; }

		[Display(Name = "文章")]
		[Required(ErrorMessage = "請選擇文章")]
		public int? PageId { get; set; }

		[Display(Name = "動作")]
		[Required(ErrorMessage = "請選擇動作")]
		public string? ActionType { get; set; }

		[Display(Name = "時間")]
		[Required(ErrorMessage = "請填時間")]
		public DateTime? ScheduledDate { get; set; }
	}

	public class ScheduleFormDto : ScheduleEditDto
	{
		/// <summary>已經決定是哪一篇時（修改，或從文章編輯頁新增）顯示標題，不能換</summary>
		public string? Title { get; set; }

		public List<ScheduleArticleDto> Articles { get; set; } = new();
	}

	public record ScheduleArticleDto(int PageId, string Title, string Status)
	{
		public string Label => $"{Title}（{ArticleCodes.StatusText(Status)}）";
	}
}
