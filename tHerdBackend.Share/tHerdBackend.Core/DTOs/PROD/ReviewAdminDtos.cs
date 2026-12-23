namespace tHerdBackend.Core.DTOs.PROD
{
	/// <summary>後台商品評價清單的條件</summary>
	public class ReviewFilter
	{
		public const string All = "all";
		public const string Visible = "visible";
		public const string Hidden = "hidden";

		public static readonly IReadOnlyList<(string Value, string Text)> Tabs =
			[(All, "全部"), (Visible, "公開中"), (Hidden, "已隱藏")];

		public string? Tab { get; set; }

		/// <summary>比對標題、內容與商品名稱</summary>
		public string? Keyword { get; set; }

		public int? ProductId { get; set; }
		public int? UserNumberId { get; set; }
		public int? Rating { get; set; }
	}

	public class ReviewRowDto
	{
		public int ReviewId { get; set; }
		public int ProductId { get; set; }
		public string ProductName { get; set; } = string.Empty;
		public int Rating { get; set; }
		public string? Title { get; set; }
		public string? Content { get; set; }
		public int UserNumberId { get; set; }

		/// <summary>會員帳號已經不在時是 null</summary>
		public string? UserName { get; set; }

		public DateTime CreatedDate { get; set; }
		public bool IsVisible { get; set; }
	}

	public class ReviewDetailsDto : ReviewRowDto
	{
		/// <summary>隱藏或恢復的時間，沒有動過是 null</summary>
		public DateTime? RevisedDate { get; set; }

		public decimal ProductAvgRating { get; set; }
		public int ProductReviewCount { get; set; }
	}
}
