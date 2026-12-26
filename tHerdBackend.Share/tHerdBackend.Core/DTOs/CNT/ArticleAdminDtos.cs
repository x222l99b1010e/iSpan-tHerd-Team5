using System.ComponentModel.DataAnnotations;

namespace tHerdBackend.Core.DTOs.CNT
{
	/// <summary>後台文章清單的查詢條件</summary>
	public class ArticleFilter
	{
		public const string All = "all";
		public const string Trash = ArticleCodes.Trashed;

		/// <summary>Value 除了「全部」都是狀態代碼；「全部」不含回收桶</summary>
		public static readonly IReadOnlyList<(string Value, string Text)> Tabs =
			[(All, "全部"), .. ArticleCodes.EditableStatuses, (Trash, "回收桶")];

		public string? Tab { get; set; }
		public string? Keyword { get; set; }
		public int? PageTypeId { get; set; }
		public int? TagId { get; set; }
	}

	public class ArticleRowDto
	{
		public int PageId { get; set; }
		public string Title { get; set; } = string.Empty;
		public string TypeName { get; set; } = string.Empty;
		public string Status { get; set; } = string.Empty;
		public bool HasContent { get; set; }

		/// <summary>付費文章的價格；免費是 null</summary>
		public decimal? Price { get; set; }

		/// <summary>已經付款的購買筆數</summary>
		public int Buyers { get; set; }

		public List<string> Tags { get; set; } = new();
		public DateTime? NextDate { get; set; }
		public string? NextAction { get; set; }
		public DateTime ChangedDate { get; set; }
	}

	public record ArticleTypeDto(int PageTypeId, string TypeName);

	public record ArticleTagOptionDto(int TagId, string TagName, bool IsActive)
	{
		public string Label => IsActive ? TagName : TagName + "（已停用）";
	}

	/// <summary>文章的基本資料。新增時只建立草稿，內容區塊到編輯頁再加</summary>
	public class ArticleEditDto
	{
		public const int MaxTags = 20;

		/// <summary>沒有設定試閱字數的付費文章，試閱幾個字</summary>
		public const int DefaultPreviewLength = 200;

		/// <summary>0 是新增</summary>
		public int PageId { get; set; }

		public string? Version { get; set; }

		[Display(Name = "標題")]
		[Required(ErrorMessage = "請填標題")]
		[StringLength(255, ErrorMessage = "標題最多 255 字")]
		public string Title { get; set; } = string.Empty;

		[Display(Name = "分類")]
		[Required(ErrorMessage = "請選擇分類")]
		public int? PageTypeId { get; set; }

		[Display(Name = "狀態")]
		public string Status { get; set; } = ArticleCodes.Draft;

		[Display(Name = "標籤")]
		public List<int> TagIds { get; set; } = new();

		/// <summary>付費設定只在編輯頁，新文章一律先是免費</summary>
		[Display(Name = "閱讀權限")]
		public bool IsPaid { get; set; }

		/// <summary>付費才需要。LINE Pay 只收整數</summary>
		[Display(Name = "價格")]
		[Range(1, 100_000, ErrorMessage = "請填 1 到 100,000 的整數")]
		public int? Price { get; set; }

		/// <summary>付費才需要。空的是 <see cref="DefaultPreviewLength"/></summary>
		[Display(Name = "試閱字數")]
		[Range(0, 1000, ErrorMessage = "請填 0 到 1,000 的整數")]
		public int? PreviewLength { get; set; }
	}

	/// <summary>新增視窗與編輯頁共用：基本資料、選項，加上只供查看的資訊</summary>
	public class ArticleFormDto : ArticleEditDto
	{
		public List<ArticleTypeDto> Types { get; set; } = new();

		/// <summary>啟用中的標籤，加上這篇文章已經選用的（可能已停用）</summary>
		public List<ArticleTagOptionDto> Tags { get; set; } = new();

		public int Buyers { get; set; }
		public DateTime? PublishedDate { get; set; }
		public DateTime CreatedDate { get; set; }
		public DateTime? RevisedDate { get; set; }
	}

	/// <summary>一篇文章的內容區塊，網址與 HTML 都已經過濾，可以直接顯示</summary>
	public class ArticleBlockDto
	{
		public int PageBlockId { get; set; }
		public string BlockType { get; set; } = string.Empty;
		public string? Html { get; set; }
		public string? ImageUrl { get; set; }
		public string? ImageAlt { get; set; }

		/// <summary>用到的圖片有停用或刪除的，前台不會顯示那一張</summary>
		public bool HasHiddenImage { get; set; }
		public string? LinkText { get; set; }
		public string? LinkUrl { get; set; }

		/// <summary>按鈕按下去要開的網址：站內路徑會接上前台的網址。沒有設定前台網址時是 null，不能點</summary>
		public string? LinkHref { get; set; }
	}

	/// <summary>預覽視窗：標題與全部內容</summary>
	public class ArticlePreviewDto
	{
		public string Title { get; set; } = string.Empty;
		public string TypeName { get; set; } = string.Empty;
		public string Status { get; set; } = string.Empty;
		public List<string> Tags { get; set; } = new();
		public List<ArticleBlockDto> Blocks { get; set; } = new();
	}

	/// <summary>新增、修改一個內容區塊。類型建立後不能改</summary>
	public class ArticleBlockEditDto
	{
		public const int MaxLinkTextLength = 100;

		/// <summary>0 是新增</summary>
		public int PageBlockId { get; set; }

		public int PageId { get; set; }
		public long Version { get; set; }
		public string BlockType { get; set; } = BlockCodes.RichText;

		[Display(Name = "內容")]
		public string? Html { get; set; }

		[Display(Name = "圖片")]
		public int? ImgId { get; set; }

		[Display(Name = "按鈕文字")]
		[StringLength(MaxLinkTextLength, ErrorMessage = "按鈕文字最多 100 字")]
		public string? LinkText { get; set; }

		[Display(Name = "連到哪裡")]
		public string? LinkUrl { get; set; }
	}

	public class ArticleBlockFormDto : ArticleBlockEditDto
	{
		public string? ImageUrl { get; set; }
	}
}
