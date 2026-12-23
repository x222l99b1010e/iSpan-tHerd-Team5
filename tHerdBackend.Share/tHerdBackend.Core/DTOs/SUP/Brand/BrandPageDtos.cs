namespace tHerdBackend.Core.DTOs.SUP.Brand
{
	/// <summary>輪播與選單上的一個品牌</summary>
	public class BrandCardDto
	{
		public int BrandId { get; set; }
		public string BrandName { get; set; } = "";
		public string? LogoUrl { get; set; }
	}

	/// <summary>品牌 A–Z 的一組，Letter 是 A 到 Z，其他開頭都算在 0-9</summary>
	public record BrandGroupDto(string Letter, List<BrandGroupItemDto> Brands);

	/// <param name="DiscountRate">進行中的折扣，0.8 是 8 折；沒有是 null</param>
	public record BrandGroupItemDto(int BrandId, string BrandName, decimal? DiscountRate);

	/// <summary>前台的品牌頁</summary>
	public class BrandPageDto
	{
		public int BrandId { get; set; }
		public string BrandName { get; set; } = "";
		public string? BannerUrl { get; set; }

		/// <summary>按橫幅要去的地方；沒有設定是 null</summary>
		public string? BannerLinkUrl { get; set; }

		/// <summary>進行中的折扣，0.8 是 8 折；沒有是 null</summary>
		public decimal? DiscountRate { get; set; }
		public DateOnly? DiscountEnd { get; set; }

		/// <summary>上架中的商品數</summary>
		public int ProductCount { get; set; }

		/// <summary>已付款的訂單一共賣了幾件</summary>
		public int SoldQty { get; set; }
		public int FavoriteCount { get; set; }
		public string? SupplierName { get; set; }

		public List<BrandButtonDto> Buttons { get; set; } = new();

		/// <summary>啟用中的版面；還沒有啟用任何版本的品牌是空的，改看 Highlights 與 SideImages</summary>
		public List<BrandBlockDto> Blocks { get; set; } = new();
		public List<BrandHighlightDto> Highlights { get; set; } = new();
		public List<string> SideImages { get; set; } = new();
	}

	/// <summary>品牌頁的分類按鈕，只有這個品牌有商品的分類</summary>
	public class BrandButtonDto
	{
		public int ProductTypeId { get; set; }
		public string Text { get; set; } = "";
		public string Slug { get; set; } = "";
	}

	/// <param name="Type">BrandBlockTypes 的重點說明或文章</param>
	/// <param name="Content">已經過濾的 HTML</param>
	public record BrandBlockDto(string Type, int ContentId, string Title, string Content);

	/// <summary>舊的重點說明，同一個標題底下有好幾段。Items 是已經過濾的 HTML</summary>
	public record BrandHighlightDto(string Title, List<string> Items);

	/// <summary>品牌頁上由版面版本決定的部分</summary>
	public record BrandPageLayoutDto(string? BannerLinkUrl, List<BrandBlockDto> Blocks, List<BrandHighlightDto> Highlights);
}
