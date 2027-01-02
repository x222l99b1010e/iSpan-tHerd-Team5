namespace tHerdBackend.Core.DTOs.CNT
{
	public class FoodCategoryDto
	{
		public int Id { get; set; }
		public string Name { get; set; } = "";
	}

	/// <summary>食材清單的查詢條件</summary>
	public class FoodQuery
	{
		public string? Keyword { get; set; }
		public int? CategoryId { get; set; }

		/// <summary>name（預設）、category、match（名稱最符合關鍵字的在前面）</summary>
		public string? Sort { get; set; }

		/// <summary>指定營養素時改用它的含量由高到低排，並且一起帶出含量</summary>
		public int? AnalyteId { get; set; }

		public int Page { get; set; } = 1;
		public int PageSize { get; set; } = 24;
	}

	public class FoodListItemDto
	{
		public int SampleId { get; set; }
		public string Name { get; set; } = "";
		public string? NameEn { get; set; }
		public string? AliasName { get; set; }
		public string CategoryName { get; set; } = "";

		/// <summary>查詢條件有指定營養素時，每 100 克的含量；null 是沒有資料</summary>
		public decimal? NutrientValue { get; set; }
	}

	public class FoodDetailDto
	{
		public int SampleId { get; set; }
		public string Name { get; set; } = "";
		public string? NameEn { get; set; }
		public string? AliasName { get; set; }
		public string CategoryName { get; set; } = "";
		public string? Description { get; set; }
		public List<FoodNutrientDto> Nutrients { get; set; } = [];
	}

	/// <summary>一種食材的一項營養素</summary>
	public class FoodNutrientDto
	{
		public int AnalyteId { get; set; }
		public string Name { get; set; } = "";
		public string Category { get; set; } = "";

		/// <summary>沒有單位的是比值（脂肪酸 P／M／S）</summary>
		public string? Unit { get; set; }

		/// <summary>每 100 克的含量。null 是沒有資料，和 0 不同</summary>
		public decimal? Value { get; set; }

		/// <summary>熱量</summary>
		public bool IsEnergy { get; set; }

		/// <summary>水分、灰分：不是營養素，幾乎每種食材都是最多的，放進圖表會看不到其他的</summary>
		public bool IsBulk { get; set; }
	}

	public class AnalyteDto
	{
		public int AnalyteId { get; set; }
		public string Name { get; set; } = "";
		public string Category { get; set; } = "";
		public string? Unit { get; set; }

		/// <summary>選單預設先列出來的常見營養素</summary>
		public bool IsCommon { get; set; }
	}

	/// <summary>幾種食材的營養素比較</summary>
	public class FoodComparisonDto
	{
		public List<ComparedFoodDto> Foods { get; set; } = [];
		public List<ComparedAnalyteDto> Analytes { get; set; } = [];
	}

	public class ComparedFoodDto
	{
		public int SampleId { get; set; }
		public string Name { get; set; } = "";
	}

	public class ComparedAnalyteDto : AnalyteDto
	{
		/// <summary>和 Foods 的順序相同；null 是沒有資料</summary>
		public List<decimal?> Values { get; set; } = [];
	}
}
