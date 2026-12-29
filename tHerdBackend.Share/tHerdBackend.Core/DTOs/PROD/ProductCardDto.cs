namespace tHerdBackend.Core.DTOs.PROD
{
	/// <summary>前台的商品卡片。搜尋、分類、熱銷、標籤商品與我的收藏都用這一份</summary>
	public class ProductCardDto
	{
		public int ProductId { get; set; }
		public string ProductName { get; set; } = "";
		public string BrandName { get; set; } = "";

		/// <summary>標籤代碼，畫面用它決定顏色</summary>
		public string? Badge { get; set; }
		public string? BadgeName { get; set; }

		/// <summary>「加入購物車」直接加的規格。主規格不能買，或還有其他規格可以買時是 0，要到商品頁選規格</summary>
		public int MainSkuId { get; set; }

		/// <summary>沒有任何規格可以買</summary>
		public bool IsSoldOut { get; set; }

		public string? ImageUrl { get; set; }

		/// <summary>成交單價：有優惠價用優惠價，沒有用單價</summary>
		public decimal BillingPrice { get; set; }

		/// <summary>劃掉的原價</summary>
		public decimal ListPrice { get; set; }

		/// <summary>進行中的品牌折扣，0.8 是 8 折；沒有折扣是 null</summary>
		public decimal? BrandDiscountRate { get; set; }

		/// <summary>品牌折扣後一件多少，結帳時才折；沒有折扣是 null</summary>
		public decimal? DiscountedPrice { get; set; }

		public decimal AvgRating { get; set; }
		public int ReviewCount { get; set; }
		public int FavoriteCount { get; set; }
		public int LikeCount { get; set; }
		public bool IsPublished { get; set; }

		/// <summary>只有「我的收藏」有值</summary>
		public DateTime? FavoritedDate { get; set; }
	}
}
