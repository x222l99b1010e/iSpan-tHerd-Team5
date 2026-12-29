namespace tHerdBackend.Core.DTOs.PROD
{
	/// <summary>前台商品搜尋的條件</summary>
	public class ProductSearchDto
	{
		public int PageIndex { get; set; } = 1;
		public int PageSize { get; set; } = 40;

		/// <summary>比對商品名稱、品牌與分類；是數字時也比對商品編號</summary>
		public string? Keyword { get; set; }

		/// <summary>包含底下所有分類</summary>
		public int? ProductTypeId { get; set; }

		/// <summary>只找這幾個商品（最近瀏覽）</summary>
		public List<int>? ProductIds { get; set; }

		public List<int>? BrandIds { get; set; }
		public decimal? MinPrice { get; set; }
		public decimal? MaxPrice { get; set; }

		/// <summary>星等，可以複選：4 是平均 4 分以上、不到 5 分</summary>
		public List<int>? Rating { get; set; }

		public List<AttributeFilterDto>? AttributeFilters { get; set; }

		/// <summary>商品標籤代碼（特價、新品、試用…）</summary>
		public string? Badge { get; set; }

		/// <summary>只列賣出過的商品，依銷量排序</summary>
		public bool Hot { get; set; }

		/// <summary>newest、price、name、brand、rating；沒有指定時照這份清單原本的順序</summary>
		public string? SortBy { get; set; }
		public bool SortDesc { get; set; }
	}

	/// <summary>
	/// 只在某個範圍裡找商品。由後端決定，不能從瀏覽器傳進來
	/// </summary>
	/// <param name="TagId">綁了這個標籤的商品</param>
	/// <param name="FavoriteUserNumberId">這位會員收藏的商品，已經下架的也列出來</param>
	public record ProductScope(int? TagId = null, int? FavoriteUserNumberId = null);
}
