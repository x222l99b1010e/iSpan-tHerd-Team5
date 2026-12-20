using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using X.PagedList;

namespace tHerdBackend.CNT.Rcl.Areas.CNT.ViewModels
{
	/// <summary>食材清單頁</summary>
	public class NutritionIndexVM
	{
		public required IPagedList<NutritionRowVM> Items { get; init; }
		public string Keyword { get; init; } = "";
		public int? CategoryId { get; init; }
		public int? DataTypeId { get; init; }
		public string SortField { get; init; } = "";
		public string SortOrder { get; init; } = "";
		public required List<SelectListItem> Categories { get; init; }
		public required List<SelectListItem> DataTypes { get; init; }
	}

	public class NutritionRowVM
	{
		public int SampleId { get; init; }
		public string IntegrationCode { get; init; } = "";
		public string SampleName { get; init; } = "";
		public string? AliasName { get; init; }
		public string CategoryName { get; init; } = "";
		public string DataTypeName { get; init; } = "";
		/// <summary>有數值的營養項目數（空值不算）</summary>
		public int FilledCount { get; init; }
		public int MeasurementCount { get; init; }
		public DateTime UpdatedDate { get; init; }
	}

	/// <summary>食材基本資料的新增、編輯欄位</summary>
	public class NutritionSampleInput
	{
		public int SampleId { get; set; }

		[Display(Name = "整合編號")]
		[Required(ErrorMessage = "請輸入整合編號")]
		[RegularExpression(@"^[A-Za-z0-9\-]{1,20}$", ErrorMessage = "整合編號只能用英文、數字和「-」，最多 20 字")]
		public string IntegrationCode { get; set; } = "";

		[Display(Name = "樣品名稱")]
		[Required(ErrorMessage = "請輸入樣品名稱")]
		[StringLength(100, ErrorMessage = "樣品名稱最多 100 字")]
		public string SampleName { get; set; } = "";

		[Display(Name = "俗名")]
		[StringLength(100, ErrorMessage = "俗名最多 100 字")]
		public string? AliasName { get; set; }

		[Display(Name = "英文名稱")]
		[StringLength(255, ErrorMessage = "英文名稱最多 255 字")]
		public string? SampleNameEn { get; set; }

		[Display(Name = "內容物描述")]
		[StringLength(500, ErrorMessage = "內容物描述最多 500 字")]
		public string? ContentDesc { get; set; }

		[Display(Name = "食品分類")]
		[Required(ErrorMessage = "請選擇食品分類")]
		public int? CategoryId { get; set; }

		[Display(Name = "資料類別")]
		[Required(ErrorMessage = "請選擇資料類別")]
		public int? DataTypeId { get; set; }

		[Display(Name = "廢棄率（%）")]
		[Range(typeof(decimal), "0", "100", ErrorMessage = "廢棄率要介於 0 到 100")]
		public decimal? WasteRate { get; set; }
	}

	public class NutritionSampleFormVM
	{
		public NutritionSampleInput Input { get; set; } = new();
		public List<SelectListItem> Categories { get; set; } = new();
		public List<SelectListItem> DataTypes { get; set; } = new();
	}

	/// <summary>編輯頁：基本資料＋營養數值</summary>
	public class NutritionEditVM : NutritionSampleFormVM
	{
		public List<NutritionGroupVM> Groups { get; set; } = new();
		/// <summary>這個食材還沒有的營養素（新增用）</summary>
		public List<NutritionAnalyteOptionVM> MissingAnalytes { get; set; } = new();
		/// <summary>一單位食材的重量；沒有資料為 null</summary>
		public string? UnitWeight { get; init; }
	}

	/// <summary>檢視、刪除確認頁</summary>
	public class NutritionDetailVM
	{
		public NutritionSampleInput Sample { get; init; } = new();
		public string CategoryName { get; init; } = "";
		public string DataTypeName { get; init; } = "";
		public List<NutritionGroupVM> Groups { get; init; } = new();
		/// <summary>一單位食材的重量；沒有資料為 null</summary>
		public string? UnitWeight { get; init; }
		public int MeasurementCount => Groups.Sum(g => g.Rows.Count);
	}

	public class NutritionGroupVM
	{
		public string CategoryName { get; init; } = "";
		public List<NutritionValueVM> Rows { get; init; } = new();
	}

	public class NutritionValueVM
	{
		public long MeasurementId { get; init; }
		public string AnalyteName { get; init; } = "";
		public string? Unit { get; init; }
		public decimal? ValuePer100g { get; init; }
		public int? SampleCount { get; init; }
		public decimal? StdDev { get; init; }
		public decimal? ValuePerServing { get; init; }
	}

	public class NutritionAnalyteOptionVM
	{
		public int AnalyteId { get; init; }
		public string Label { get; init; } = "";
	}

	/// <summary>一筆營養數值的輸入（AJAX）。空白代表「沒有資料」，存成 NULL 而不是 0</summary>
	public class NutritionValueInput
	{
		/// <summary>修改既有數值時使用</summary>
		public long MeasurementId { get; set; }
		/// <summary>新增數值時使用</summary>
		public int AnalyteId { get; set; }
		public decimal? ValuePer100g { get; set; }
		public int? SampleCount { get; set; }
		public decimal? StdDev { get; set; }
		public decimal? ValuePerServing { get; set; }
	}

	/// <summary>營養素清單頁</summary>
	public class AnalyteIndexVM
	{
		public required IPagedList<AnalyteRowVM> Items { get; init; }
		public string Keyword { get; init; } = "";
		public int? CategoryId { get; init; }
		public string Popular { get; init; } = "";
		public string SortField { get; init; } = "";
		public string SortOrder { get; init; } = "";
		public required List<SelectListItem> Categories { get; init; }
	}

	public class AnalyteRowVM
	{
		public int AnalyteId { get; init; }
		public string AnalyteName { get; init; } = "";
		public string CategoryName { get; init; } = "";
		public string? DefaultUnit { get; init; }
		public bool IsPopular { get; init; }
		public int UsedCount { get; init; }
	}

	public class AnalyteFormVM
	{
		public int AnalyteId { get; set; }

		[Display(Name = "營養素名稱")]
		[Required(ErrorMessage = "請輸入營養素名稱")]
		[StringLength(100, ErrorMessage = "營養素名稱最多 100 字")]
		public string AnalyteName { get; set; } = "";

		[Display(Name = "營養素分類")]
		[Required(ErrorMessage = "請選擇營養素分類")]
		public int? AnalyteCategoryId { get; set; }

		[Display(Name = "預設單位")]
		[StringLength(50, ErrorMessage = "單位最多 50 字")]
		public string? DefaultUnit { get; set; }

		[Display(Name = "常用營養素")]
		public bool IsPopular { get; set; }

		public List<SelectListItem> Categories { get; set; } = new();
		public List<string> Units { get; set; } = new();
	}

	/// <summary>分類管理頁：食品分類與營養素分類</summary>
	public class NutritionCategoriesVM
	{
		public required List<NutritionCategoryRowVM> FoodCategories { get; init; }
		public required List<NutritionCategoryRowVM> AnalyteCategories { get; init; }
	}

	public class NutritionCategoryRowVM
	{
		public int Id { get; init; }
		public string Name { get; init; } = "";
		public int UsedCount { get; init; }
	}
}
