using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.ComponentModel.DataAnnotations;

namespace tHerdBackend.Core.DTOs.PROD
{
	/// <summary>
	/// 後台商品編輯頁的表單。長度與範圍依資料表欄位；標 BindNever 的只供顯示，不接受表單送來的值。
	/// </summary>
	public class ProductEditDto
	{
		private const double MaxMeasure = 99999999.99;   // decimal(10,2)

		public int ProductId { get; set; }

		/// <summary>開啟編輯頁時的異動時間；存檔時不同代表這段期間有別人改過</summary>
		public string? Version { get; set; }

		/// <summary>存檔後要回去的清單網址（含查詢條件與頁碼）</summary>
		public string? ReturnUrl { get; set; }

		[Display(Name = "品牌")]
		[Required(ErrorMessage = "請選擇品牌")]
		public int? BrandId { get; set; }

		[Display(Name = "商品名稱")]
		[Required(ErrorMessage = "請填寫{0}")]
		[StringLength(200, ErrorMessage = "{0}最多 {1} 字")]
		public string? ProductName { get; set; }

		[Display(Name = "商品簡述")]
		[Required(ErrorMessage = "請填寫{0}")]
		[StringLength(1000, ErrorMessage = "{0}最多 {1} 字")]
		public string? ShortDesc { get; set; }

		[Display(Name = "商品說明")]
		[Required(ErrorMessage = "請填寫{0}")]
		public string? FullDesc { get; set; }

		[Display(Name = "上架")]
		public bool IsPublished { get; set; }

		[Display(Name = "重量（公克）")]
		[Required(ErrorMessage = "請填寫{0}")]
		[Range(0, MaxMeasure, ErrorMessage = "{0}需介於 {1} 到 {2}")]
		public decimal? Weight { get; set; }

		[Display(Name = "體積")]
		[Required(ErrorMessage = "請填寫{0}")]
		[Range(0, MaxMeasure, ErrorMessage = "{0}需介於 {1} 到 {2}")]
		public decimal? VolumeCubicMeter { get; set; }

		[Display(Name = "體積單位")]
		[Required(ErrorMessage = "請選擇{0}")]
		[StringLength(10)]
		public string? VolumeUnit { get; set; }

		public List<ProductEditTypeDto> Types { get; set; } = new();

		/// <summary>規格分類，順序就是顯示順序</summary>
		public List<ProductEditSpecGroupDto> SpecGroups { get; set; } = new();

		public List<ProductEditSkuDto> Skus { get; set; } = new();

		/// <summary>圖片的檔案編號，順序就是顯示順序，第一張是主圖</summary>
		public List<int> ImageIds { get; set; } = new();

		[BindNever] public string? ProductCode { get; set; }
		[BindNever] public List<ProductImageDto> Images { get; set; } = new();
		[BindNever] public string? CreatorName { get; set; }
		[BindNever] public DateTime CreatedDate { get; set; }
		[BindNever] public string? ReviserName { get; set; }
		[BindNever] public DateTime? RevisedDate { get; set; }
	}

	public class ProductEditTypeDto
	{
		public int ProductTypeId { get; set; }
		public bool IsPrimary { get; set; }

		[BindNever] public string? Label { get; set; }
	}

	public class ProductEditSpecGroupDto
	{
		/// <summary>0 代表新的規格分類</summary>
		public int SpecificationConfigId { get; set; }

		[Display(Name = "規格分類名稱")]
		[Required(ErrorMessage = "請填寫{0}")]
		[StringLength(50, ErrorMessage = "{0}最多 {1} 字")]
		public string? GroupName { get; set; }
	}

	public class ProductEditSkuDto
	{
		private const double MaxPrice = 9999999;
		private const string CodePattern = "^[A-Za-z0-9_-]+$";   // 資料庫欄位是 varchar，存中文會變成問號

		// 綠界只收整數，價格有小數時實收會和畫面不同
		private const string WholeNumber = @"^\d+(\.0+)?$";
		private const string WholeNumberMessage = "{0}請填整數";

		/// <summary>0 代表新的 SKU</summary>
		public int SkuId { get; set; }

		[Display(Name = "規格碼")]
		[Required(ErrorMessage = "請填寫{0}")]
		[StringLength(20, ErrorMessage = "{0}最多 {1} 字")]
		[RegularExpression(CodePattern, ErrorMessage = "{0}只能用英文、數字、- 與 _")]
		public string? SpecCode { get; set; }

		[Display(Name = "條碼")]
		[StringLength(50, ErrorMessage = "{0}最多 {1} 字")]
		[RegularExpression(CodePattern, ErrorMessage = "{0}只能用英文、數字、- 與 _")]
		public string? Barcode { get; set; }

		[Display(Name = "成本價")]
		[Required(ErrorMessage = "請填寫{0}")]
		[Range(0.01, MaxPrice, ErrorMessage = "{0}需介於 {1} 到 {2}")]
		public decimal? CostPrice { get; set; }

		[Display(Name = "原價")]
		[Required(ErrorMessage = "請填寫{0}")]
		[Range(1, MaxPrice, ErrorMessage = "{0}需介於 {1} 到 {2}")]
		[RegularExpression(WholeNumber, ErrorMessage = WholeNumberMessage)]
		public decimal? ListPrice { get; set; }

		[Display(Name = "單價")]
		[Required(ErrorMessage = "請填寫{0}")]
		[Range(1, MaxPrice, ErrorMessage = "{0}需介於 {1} 到 {2}")]
		[RegularExpression(WholeNumber, ErrorMessage = WholeNumberMessage)]
		public decimal? UnitPrice { get; set; }

		/// <summary>沒有特價就留空，前台會用單價</summary>
		[Display(Name = "優惠價")]
		[Range(0, MaxPrice, ErrorMessage = "{0}需介於 {1} 到 {2}")]
		[RegularExpression(WholeNumber, ErrorMessage = WholeNumberMessage)]
		public decimal? SalePrice { get; set; }

		[Display(Name = "安全庫存量")]
		[Required(ErrorMessage = "請填寫{0}")]
		[Range(1, int.MaxValue, ErrorMessage = "{0}需大於 0")]
		public int? SafetyStockQty { get; set; }

		[Display(Name = "再訂購點")]
		[Required(ErrorMessage = "請填寫{0}")]
		[Range(1, int.MaxValue, ErrorMessage = "{0}需大於 0")]
		public int? ReorderPoint { get; set; }

		[Display(Name = "最大庫存量")]
		[Required(ErrorMessage = "請填寫{0}")]
		[Range(0, int.MaxValue, ErrorMessage = "{0}不可小於 0")]
		public int? MaxStockQty { get; set; }

		[Display(Name = "有效天數")]
		[Required(ErrorMessage = "請填寫{0}")]
		[Range(0, 36500, ErrorMessage = "{0}需介於 {1} 到 {2}")]
		public int? ShelfLifeDays { get; set; }

		[Display(Name = "上架日期")]
		[Required(ErrorMessage = "請填寫{0}")]
		[DataType(DataType.Date)]
		public DateTime? StartDate { get; set; }

		[Display(Name = "下架日期")]
		[DataType(DataType.Date)]
		public DateTime? EndDate { get; set; }

		[Display(Name = "啟用")]
		public bool IsActive { get; set; }

		/// <summary>各規格分類的值，順序與 <see cref="ProductEditDto.SpecGroups"/> 相同</summary>
		public List<string?> SpecValues { get; set; } = new();

		[BindNever] public string? SkuCode { get; set; }
		[BindNever] public int StockQty { get; set; }
	}

	/// <summary>商品編輯頁與清單查詢列的下拉選項</summary>
	public class ProductOptionsDto
	{
		public List<LoadBrandOptionDto> Brands { get; set; } = new();
		public List<ProductTypeOptionDto> Types { get; set; } = new();
	}

	public class ProductTypeOptionDto
	{
		public int ProductTypeId { get; set; }
		public string ProductTypeName { get; set; } = string.Empty;
		public string? ParentName { get; set; }

		/// <summary>不同上層底下有同名的分類，所以把上層一起顯示</summary>
		public string Label => string.IsNullOrEmpty(ParentName) ? ProductTypeName : $"{ProductTypeName}（{ParentName}）";
	}
}
