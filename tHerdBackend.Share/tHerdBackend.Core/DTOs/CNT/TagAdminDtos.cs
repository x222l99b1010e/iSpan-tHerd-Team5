using System.ComponentModel.DataAnnotations;

namespace tHerdBackend.Core.DTOs.CNT
{
	/// <summary>後台標籤清單的查詢條件</summary>
	public class TagFilter
	{
		public const string Active = "active";
		public const string Inactive = "inactive";
		public const string All = "all";

		public static readonly IReadOnlyList<(string Value, string Text)> Tabs =
			[(All, "全部"), (Active, "啟用"), (Inactive, "停用")];

		public string? Tab { get; set; }
		public string? Keyword { get; set; }
	}

	public class TagRowDto
	{
		public int TagId { get; set; }
		public string TagName { get; set; } = string.Empty;
		public int Articles { get; set; }
		public int Products { get; set; }
		public bool IsActive { get; set; }
		public string? Reviser { get; set; }
		public DateTime? RevisedDate { get; set; }
	}

	public class TagEditDto
	{
		/// <summary>0 是新增</summary>
		public int TagId { get; set; }

		public string? Version { get; set; }

		[Display(Name = "標籤名稱")]
		[Required(ErrorMessage = "請填標籤名稱")]
		[StringLength(255, ErrorMessage = "標籤名稱最多 255 字")]
		public string TagName { get; set; } = string.Empty;

		[Display(Name = "啟用")]
		public bool IsActive { get; set; } = true;
	}

	public class TagFormDto : TagEditDto
	{
		public List<TagArticleDto> Articles { get; set; } = new();
		public int ArticleCount { get; set; }
		public int ProductCount { get; set; }
	}

	public record TagArticleDto(int PageId, string Title, string Status);
}
