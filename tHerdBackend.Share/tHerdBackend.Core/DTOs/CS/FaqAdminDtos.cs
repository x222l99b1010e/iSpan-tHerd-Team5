using System.ComponentModel.DataAnnotations;

namespace tHerdBackend.Core.DTOs.CS
{
	/// <summary>後台 FAQ 清單的查詢條件</summary>
	public class FaqFilter
	{
		public const string All = "all";
		public const string Active = "active";
		public const string Inactive = "inactive";

		public static readonly IReadOnlyList<(string Value, string Text)> Tabs = [(All, "全部"), (Active, "啟用"), (Inactive, "停用")];

		public string? Tab { get; set; }
		public string? Keyword { get; set; }
		public int? CategoryId { get; set; }
	}

	public class FaqRowDto
	{
		public int FaqId { get; set; }
		public string Title { get; set; } = string.Empty;

		/// <summary>答案的文字預覽</summary>
		public string Answer { get; set; } = string.Empty;

		public string Category { get; set; } = string.Empty;

		/// <summary>分類停用時，底下的 FAQ 啟用了前台也看不到</summary>
		public bool CategoryIsActive { get; set; }

		public int OrderSeq { get; set; }
		public List<string> Keywords { get; set; } = new();
		public bool IsActive { get; set; }
		public DateTime ChangedDate { get; set; }
	}

	/// <summary>新增、修改 FAQ 的表單</summary>
	public class FaqEditDto
	{
		public const int MaxKeywords = 50;
		public const int KeywordLength = 100;

		/// <summary>0 是新增</summary>
		public int FaqId { get; set; }

		/// <summary>打開表單時的內容，存檔時用來檢查有沒有被別人改過</summary>
		public string? Version { get; set; }

		[Display(Name = "標題")]
		[Required(ErrorMessage = "請填標題")]
		[StringLength(300, ErrorMessage = "標題最多 300 字")]
		public string Title { get; set; } = string.Empty;

		[Display(Name = "答案")]
		[Required(ErrorMessage = "請填答案")]
		public string? AnswerHtml { get; set; }

		[Display(Name = "分類")]
		[Required(ErrorMessage = "請選擇分類")]
		public int? CategoryId { get; set; }

		[Display(Name = "排序")]
		[Range(0, 999_999, ErrorMessage = "請填 0 到 999,999 的整數")]
		public int? OrderSeq { get; set; }

		[Display(Name = "關鍵字")]
		public List<string> Keywords { get; set; } = new();

		[Display(Name = "啟用")]
		public bool IsActive { get; set; } = true;
	}

	/// <summary>表單畫面要的選項與紀錄</summary>
	public class FaqFormDto : FaqEditDto
	{
		public List<FaqCategoryOptionDto> Categories { get; set; } = new();
		public int HelpfulCount { get; set; }
		public int UnhelpfulCount { get; set; }
		public DateTime? PublishedDate { get; set; }
		public DateTime? CreatedDate { get; set; }
		public DateTime? RevisedDate { get; set; }
	}

	public record FaqCategoryOptionDto(int CategoryId, string Name, bool IsActive)
	{
		public string Label => IsActive ? Name : $"{Name}（已停用）";
	}

	/// <summary>關鍵字清單的一列：同一個關鍵字掛在哪些 FAQ</summary>
	public class FaqKeywordRowDto
	{
		public string Keyword { get; set; } = string.Empty;
		public List<string> Faqs { get; set; } = new();
		public DateTime CreatedDate { get; set; }
	}

	/// <summary>新增、修改關鍵字的表單，一次管理這個關鍵字掛在哪些 FAQ</summary>
	public class FaqKeywordEditDto
	{
		/// <summary>修改前的關鍵字，空白是新增</summary>
		public string? Original { get; set; }

		/// <summary>打開表單時的內容，存檔時用來檢查有沒有被別人改過</summary>
		public string? Version { get; set; }

		[Display(Name = "關鍵字")]
		[Required(ErrorMessage = "請填關鍵字")]
		[StringLength(FaqEditDto.KeywordLength, ErrorMessage = "關鍵字最多 100 字")]
		public string Keyword { get; set; } = string.Empty;

		[Display(Name = "所屬 FAQ")]
		public List<int> FaqIds { get; set; } = new();
	}

	public class FaqKeywordFormDto : FaqKeywordEditDto
	{
		public List<FaqOptionDto> Faqs { get; set; } = new();
	}

	public record FaqOptionDto(int FaqId, string Title, string Category, bool IsActive)
	{
		public string Label => IsActive ? Title : $"{Title}（已停用）";
	}
}
