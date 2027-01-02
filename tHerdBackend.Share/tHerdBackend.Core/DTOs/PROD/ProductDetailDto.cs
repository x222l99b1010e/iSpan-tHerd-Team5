namespace tHerdBackend.Core.DTOs.PROD
{
	/// <summary>前台商品頁。只放畫面用得到的，成本、供應商、建檔人員與會員編號都不送出去</summary>
	public class ProductDetailDto
	{
		public int ProductId { get; set; }
		public string ProductName { get; set; } = "";
		public string? ProductCode { get; set; }
		public int BrandId { get; set; }
		public string BrandName { get; set; } = "";

		/// <summary>停用的品牌沒有品牌頁，畫面只顯示名稱，不給連結</summary>
		public bool IsBrandActive { get; set; }

		/// <summary>標籤代碼，畫面用它決定顏色</summary>
		public string? Badge { get; set; }
		public string? BadgeName { get; set; }
		public string? ShortDesc { get; set; }
		public string? FullDesc { get; set; }

		/// <summary>公克</summary>
		public decimal? Weight { get; set; }

		/// <summary>一開始選的規格；全部都不能賣時是 0</summary>
		public int MainSkuId { get; set; }

		public string? ImageUrl { get; set; }
		public decimal AvgRating { get; set; }
		public int ReviewCount { get; set; }

		/// <summary>進行中的品牌折扣，0.8 是 8 折；沒有折扣時三個都是 null</summary>
		public decimal? BrandDiscountRate { get; set; }
		public DateOnly? BrandDiscountStart { get; set; }
		public DateOnly? BrandDiscountEnd { get; set; }

		public List<ProductSpecDto> Skus { get; set; } = [];
		public List<ProductPhotoDto> Images { get; set; } = [];
		public List<ProductIngredientDto> Ingredients { get; set; } = [];
		public List<ProductAttributeDto> Attributes { get; set; } = [];

		/// <summary>最新的評價。則數很多時只帶一部分，總數看 ReviewCount</summary>
		public List<ProductReviewDto> Reviews { get; set; } = [];

		/// <summary>1～5 星各有幾則，依序放</summary>
		public int[] RatingCounts { get; set; } = new int[5];
	}

	/// <summary>商品頁可以選的規格，只有現在能賣的</summary>
	public class ProductSpecDto
	{
		public int SkuId { get; set; }
		public string OptionName { get; set; } = "";
		public decimal BillingPrice { get; set; }
		public decimal ListPrice { get; set; }

		/// <summary>品牌折扣後一件多少，結帳時才折；沒有折扣是 null</summary>
		public decimal? DiscountedPrice { get; set; }

		/// <summary>可以出貨的件數，不含已過期的批號</summary>
		public int StockQty { get; set; }
	}

	public class ProductPhotoDto
	{
		public int ImageId { get; set; }
		public string FileUrl { get; set; } = "";
		public string? AltText { get; set; }
	}

	public class ProductIngredientDto
	{
		public int IngredientId { get; set; }
		public string IngredientName { get; set; } = "";
		public string? Alias { get; set; }
		public decimal? Amount { get; set; }
		public string? Unit { get; set; }
		public string? Note { get; set; }
	}

	/// <summary>同一個屬性有多個值時合成一列</summary>
	public class ProductAttributeDto
	{
		public string Name { get; set; } = "";
		public List<string> Values { get; set; } = [];
	}

	public class ProductReviewDto
	{
		public int ReviewId { get; set; }

		/// <summary>遮過的姓名，例如「王○明」</summary>
		public string UserName { get; set; } = "";
		public int Rating { get; set; }
		public string? Title { get; set; }
		public string? Content { get; set; }
		public DateTime CreatedDate { get; set; }
		public List<string> Images { get; set; } = [];
	}
}
