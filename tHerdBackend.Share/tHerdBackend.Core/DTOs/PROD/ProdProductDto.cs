namespace tHerdBackend.Core.DTOs.PROD
{
	/// <summary>後台商品清單的一筆</summary>
	public class ProdProductDto
	{
		public int ProductId { get; set; }
		public string ProductCode { get; set; } = "";
		public string ProductName { get; set; } = "";
		public string BrandName { get; set; } = "";
		public string? SupplierName { get; set; }
		public string? ProductTypeName { get; set; }
		public bool IsPublished { get; set; }
		public string CreatorName { get; set; } = "";
		public DateTime CreatedDate { get; set; }
	}
}
