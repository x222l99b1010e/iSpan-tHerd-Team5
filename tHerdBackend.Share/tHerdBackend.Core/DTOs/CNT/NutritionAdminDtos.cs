using System.ComponentModel.DataAnnotations;

namespace tHerdBackend.Core.DTOs.CNT
{
	/// <summary>後台食材清單的查詢條件</summary>
	public class FoodFilter
	{
		public string? Keyword { get; set; }
		public int? CategoryId { get; set; }
		public int? DataTypeId { get; set; }
	}

	public class FoodRowDto
	{
		public int SampleId { get; set; }
		public string IntegrationCode { get; set; } = string.Empty;
		public string SampleName { get; set; } = string.Empty;
		public string? AliasName { get; set; }
		public string CategoryName { get; set; } = string.Empty;
		public string DataTypeName { get; set; } = string.Empty;

		/// <summary>有填含量的營養素數量；沒有資料的不算</summary>
		public int FilledCount { get; set; }

		public int ValueCount { get; set; }
		public DateTime ChangedDate { get; set; }
	}

	/// <summary>下拉選單的一個選項</summary>
	public record NutritionOptionDto(int Id, string Name);

	/// <summary>食材的基本資料</summary>
	public class FoodEditDto
	{
		/// <summary>0 是新增</summary>
		public int SampleId { get; set; }

		public string? Version { get; set; }

		/// <summary>建立後不能改</summary>
		[Display(Name = "整合編號")]
		[Required(ErrorMessage = "請填整合編號")]
		[RegularExpression(@"^[A-Za-z0-9\-]{1,20}$", ErrorMessage = "整合編號只能用英文、數字和「-」，最多 20 字")]
		public string IntegrationCode { get; set; } = string.Empty;

		[Display(Name = "樣品名稱")]
		[Required(ErrorMessage = "請填樣品名稱")]
		[StringLength(100, ErrorMessage = "樣品名稱最多 100 字")]
		public string SampleName { get; set; } = string.Empty;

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

	public class FoodFormDto : FoodEditDto
	{
		public List<NutritionOptionDto> Categories { get; set; } = new();
		public List<NutritionOptionDto> DataTypes { get; set; } = new();
	}

	/// <summary>一個食材的全部營養數值，依營養素分類分組</summary>
	public class FoodValuesDto
	{
		public int SampleId { get; set; }

		/// <summary>一單位食材的重量；沒有資料是 null</summary>
		public string? UnitWeight { get; set; }

		public List<FoodValueGroupDto> Groups { get; set; } = new();

		/// <summary>這個食材還沒有的營養素</summary>
		public List<NutritionOptionDto> Missing { get; set; } = new();

		public int Count => Groups.Sum(g => g.Rows.Count);
	}

	public record FoodValueGroupDto(string CategoryName, List<FoodValueDto> Rows);

	/// <summary>一筆營養數值。空白代表沒有資料，存成 NULL 而不是 0</summary>
	public class FoodValueEditDto
	{
		public const int MaxPerSave = 500;

		/// <summary>修改既有的數值用</summary>
		public long MeasurementId { get; set; }

		/// <summary>新增時選的營養素</summary>
		public int AnalyteId { get; set; }

		public string? Version { get; set; }
		public decimal? ValuePer100g { get; set; }
		public int? SampleCount { get; set; }
		public decimal? StdDev { get; set; }
		public decimal? ValuePerServing { get; set; }
	}

	public class FoodValueDto : FoodValueEditDto
	{
		public string AnalyteName { get; set; } = string.Empty;
		public string? Unit { get; set; }
	}

	/// <summary>食材詳細視窗</summary>
	public class FoodDetailsDto
	{
		public FoodEditDto Food { get; set; } = new();
		public string CategoryName { get; set; } = string.Empty;
		public string DataTypeName { get; set; } = string.Empty;
		public FoodValuesDto Values { get; set; } = new();
	}

	/// <summary>後台營養素清單的查詢條件</summary>
	public class AnalyteFilter
	{
		public string? Keyword { get; set; }
		public int? CategoryId { get; set; }
		public bool? Popular { get; set; }
	}

	public class AnalyteRowDto
	{
		public int AnalyteId { get; set; }
		public string AnalyteName { get; set; } = string.Empty;
		public string CategoryName { get; set; } = string.Empty;
		public string? DefaultUnit { get; set; }
		public bool IsPopular { get; set; }
		public int UsedCount { get; set; }
	}

	public class AnalyteEditDto
	{
		/// <summary>0 是新增</summary>
		public int AnalyteId { get; set; }

		public string? Version { get; set; }

		[Display(Name = "營養素名稱")]
		[Required(ErrorMessage = "請填營養素名稱")]
		[StringLength(100, ErrorMessage = "營養素名稱最多 100 字")]
		public string AnalyteName { get; set; } = string.Empty;

		[Display(Name = "營養素分類")]
		[Required(ErrorMessage = "請選擇營養素分類")]
		public int? AnalyteCategoryId { get; set; }

		[Display(Name = "預設單位")]
		[StringLength(50, ErrorMessage = "單位最多 50 字")]
		public string? DefaultUnit { get; set; }

		[Display(Name = "常用營養素")]
		public bool IsPopular { get; set; }
	}

	public class AnalyteFormDto : AnalyteEditDto
	{
		public List<NutritionOptionDto> Categories { get; set; } = new();
		public List<string> Units { get; set; } = new();
	}

	/// <summary>分類管理頁的一種分類：食品分類或營養素分類，兩者互不相關</summary>
	public class NutritionCategoryEditDto
	{
		public const string Food = "food";
		public const string Analyte = "analyte";

		[Required]
		[RegularExpression($"^({Food}|{Analyte})$")]
		public string Type { get; set; } = string.Empty;

		/// <summary>0 是新增</summary>
		public int Id { get; set; }

		[Display(Name = "分類名稱")]
		[Required(ErrorMessage = "請填分類名稱")]
		public string Name { get; set; } = string.Empty;

		/// <summary>名稱的欄位長度，兩張資料表不一樣</summary>
		public int MaxLength => Type == Food ? 100 : 50;
	}

	public record NutritionCategoryRowDto(int Id, string Name, int UsedCount);
}
