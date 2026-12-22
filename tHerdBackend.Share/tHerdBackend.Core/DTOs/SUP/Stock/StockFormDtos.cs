using System.ComponentModel.DataAnnotations;
using tHerdBackend.Core.Utilities;

namespace tHerdBackend.Core.DTOs.SUP.Stock
{
	/// <summary>庫存操作視窗與批號調整視窗可以選的動作</summary>
	public static class StockActions
	{
		public const string Purchase = "Purchase";
		public const string Increase = "Increase";
		public const string Decrease = "Decrease";
		public const string Expire = "Expire";
	}

	/// <summary>兩個異動視窗共用的欄位</summary>
	public abstract class StockChangeFormDto
	{
		public const int MaxQty = 1_000_000;
		public const int MaxRemarkLength = 500;

		[Display(Name = "操作")]
		[Required(ErrorMessage = "請選擇要做的操作")]
		public string? Operation { get; set; }

		[Display(Name = "數量")]
		[Required(ErrorMessage = "請填數量")]
		[Range(1, MaxQty, ErrorMessage = "數量請填 1 以上的整數")]
		public int? Qty { get; set; }

		[Display(Name = "備註")]
		[StringLength(MaxRemarkLength, ErrorMessage = "備註最多 500 字")]
		public string? Remark { get; set; }
	}

	/// <summary>庫存操作：對一個 SKU 入庫（建立新批號）或減少（先到期的批號先扣）</summary>
	public class StockMoveDto : StockChangeFormDto, IValidatableObject
	{
		[Display(Name = "SKU")]
		[Required(ErrorMessage = "請選擇 SKU")]
		public int? SkuId { get; set; }

		[Display(Name = "製造日期")]
		[DataType(DataType.Date)]
		public DateTime? ManufactureDate { get; set; }

		[Display(Name = "到期日")]
		[DataType(DataType.Date)]
		public DateTime? ExpireDate { get; set; }

		public IEnumerable<ValidationResult> Validate(ValidationContext context)
		{
			if (Operation is not (StockActions.Purchase or StockActions.Increase)) yield break;

			if (ManufactureDate == null)
				yield return new ValidationResult("請填製造日期", [nameof(ManufactureDate)]);
			else if (ManufactureDate > TaiwanTime.Today)
				yield return new ValidationResult("製造日期不能晚於今天", [nameof(ManufactureDate)]);
			if (ExpireDate <= ManufactureDate)
				yield return new ValidationResult("到期日要晚於製造日期", [nameof(ExpireDate)]);
		}
	}

	/// <summary>調整一個批號：增加、減少，過期的批號可以報廢</summary>
	public class StockBatchMoveDto : StockChangeFormDto
	{
		public int StockBatchId { get; set; }
	}

	/// <summary>調整批號視窗上方顯示的資料</summary>
	public class StockBatchInfoDto : StockBatchRowDto
	{
		public int MaxStockQty { get; set; }

		/// <summary>這個批號最近一次異動的備註，只供參考</summary>
		public string? LastRemark { get; set; }

		/// <summary>還能增加多少，null 是不限制</summary>
		public int? Room => StockRoom.Left(MaxStockQty, TotalStock);
	}

	public class StockRemarkDto
	{
		public int StockHistoryId { get; set; }

		[Display(Name = "備註")]
		[StringLength(StockChangeFormDto.MaxRemarkLength, ErrorMessage = "備註最多 500 字")]
		public string? Remark { get; set; }
	}

	/// <summary>庫存操作的品牌選單。沒有供應商或供應商停用的品牌不能採購入庫</summary>
	public record StockBrandDto(int BrandId, string BrandName, bool? SupplierActive)
	{
		public string Label => SupplierActive switch
		{
			true => BrandName,
			false => $"{BrandName}（供應商已停用）",
			null => $"{BrandName}（沒有設定供應商）"
		};
	}

	/// <summary>庫存操作的商品選單</summary>
	public record StockProductDto(int ProductId, string ProductName, bool IsPublished)
	{
		public string Label => IsPublished ? ProductName : $"{ProductName}（未上架）";
	}

	/// <summary>庫存操作的 SKU 選單與選定後顯示的庫存</summary>
	public class StockSkuDto
	{
		public int SkuId { get; set; }
		public string SkuCode { get; set; } = string.Empty;
		public List<string> Options { get; set; } = new();
		public int StockQty { get; set; }
		public int BatchQty { get; set; }
		public int MaxStockQty { get; set; }
		public int ReorderPoint { get; set; }
		public int SafetyStockQty { get; set; }
		public int ShelfLifeDays { get; set; }

		public string Label => Options.Count == 0 ? SkuCode : $"{SkuCode}（{string.Join("、", Options)}）";

		/// <summary>還能增加多少，null 是不限制</summary>
		public int? Room => StockRoom.Left(MaxStockQty, StockQty);

		/// <summary>最多能減少多少：帳面數量和批號加總取小的</summary>
		public int Removable => Math.Min(StockQty, BatchQty);
	}

	public static class StockRoom
	{
		/// <summary>距離最大庫存量還有多少；最大庫存量填 0 是不限制，回傳 null</summary>
		public static int? Left(int maxStockQty, int stockQty)
			=> maxStockQty <= 0 ? null : Math.Max(0, maxStockQty - stockQty);
	}
}
