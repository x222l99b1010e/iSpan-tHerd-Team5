namespace tHerdBackend.Core.DTOs.PROD
{
	/// <summary>選單上的商品分類與它的下一層</summary>
	public class ProductCategoryDto
	{
		public int Id { get; set; }
		public string Name { get; set; } = "";

		/// <summary>分類頁網址的最後一段，例如 vitamins-2040</summary>
		public string Slug { get; set; } = "";
		public List<ProductCategoryDto> Children { get; set; } = [];
	}
}
