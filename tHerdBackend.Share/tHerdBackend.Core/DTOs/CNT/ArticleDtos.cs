namespace tHerdBackend.Core.DTOs.CNT
{
	public class ArticleCategoryDto
	{
		public int Id { get; set; }
		public string Name { get; set; } = "";
		public int ArticleCount { get; set; }
	}

	/// <summary>文章清單與推薦文章的一張卡片</summary>
	public class ArticleCardDto
	{
		public int PageId { get; set; }
		public string Title { get; set; } = "";
		public string CategoryName { get; set; } = "";

		/// <summary>第一段文字的開頭，已經去掉標籤</summary>
		public string Excerpt { get; set; } = "";

		/// <summary>文章裡的第一張圖；沒有圖是 null</summary>
		public string? CoverImage { get; set; }

		public DateTime? PublishedDate { get; set; }
		public bool IsPaidContent { get; set; }
	}

	/// <summary>前台文章頁</summary>
	public class ArticleViewDto
	{
		public int PageId { get; set; }
		public string Title { get; set; } = "";
		public string CategoryName { get; set; } = "";
		public DateTime? PublishedDate { get; set; }
		public bool IsPaidContent { get; set; }
		public decimal? Price { get; set; }

		/// <summary>已經下架，只有買過的會員看得到</summary>
		public bool IsArchived { get; set; }

		/// <summary>免費文章，或這位會員買過了</summary>
		public bool CanView { get; set; }

		/// <summary>還不能看全文時的試閱文字，已經去掉標籤</summary>
		public string Preview { get; set; } = "";

		/// <summary>還不能看全文時是空的</summary>
		public List<ArticleContentDto> Blocks { get; set; } = [];

		public List<ArticleTagDto> Tags { get; set; } = [];
		public List<ArticleCardDto> Recommended { get; set; } = [];
	}

	public class ArticleContentDto
	{
		/// <summary>BlockCodes 的其中一種</summary>
		public string Type { get; set; } = "";

		/// <summary>文字是過濾後的 HTML、圖片是網址、按鈕連結是 JSON（text、title、desc、url）</summary>
		public string Content { get; set; } = "";

		/// <summary>圖片的替代文字，沒有填的是空的</summary>
		public string Alt { get; set; } = "";
	}
}
