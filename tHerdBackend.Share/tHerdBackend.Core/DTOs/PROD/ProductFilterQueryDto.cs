namespace tHerdBackend.Core.DTOs.PROD
{
	/// <summary>後台商品清單的查詢條件</summary>
	public class ProductFilterQueryDto
	{
		public int PageIndex { get; set; } = 1;     // 第幾頁
		public int PageSize { get; set; } = 20;     // 每頁筆數
		public string? Keyword { get; set; }        // 關鍵字
		public int? ProductTypeId { get; set; }     // 類別編號
		public int? BrandId { get; set; }           // 品牌編號
		public string? SortBy { get; set; }         // 排序欄位
		public bool SortDesc { get; set; } = false; // 是否倒序
		public bool? IsPublished { get; set; }      // 是否上架
		public int? ProductId { get; set; }          // 商品編號
	}
}
