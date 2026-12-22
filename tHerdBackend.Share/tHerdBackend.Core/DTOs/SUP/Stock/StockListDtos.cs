using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.Utilities;

namespace tHerdBackend.Core.DTOs.SUP.Stock
{
	/// <summary>庫存清單的查詢條件，清單與匯出共用</summary>
	public class StockBatchFilter
	{
		/// <summary>SKU、批號、品牌、商品名稱</summary>
		public string? Keyword { get; set; }
		public int? SupplierId { get; set; }

		/// <summary>valid 未過期、expired 已過期、unset 沒有設定到期日</summary>
		public string? Expire { get; set; }

		/// <summary>danger 低於安全庫存、low 該補貨（低於再訂購點）</summary>
		public string? Level { get; set; }

		/// <summary>入庫日期起迄，含當天</summary>
		public DateTime? From { get; set; }
		public DateTime? To { get; set; }
	}

	/// <summary>庫存清單的一列：一個批號</summary>
	public class StockBatchRowDto
	{
		public int StockBatchId { get; set; }
		public string? SkuCode { get; set; }
		public string? BatchNumber { get; set; }
		public string? BrandName { get; set; }
		public string? ProductName { get; set; }
		public DateTime? ManufactureDate { get; set; }
		public DateTime? ExpireDate { get; set; }
		public int Qty { get; set; }

		/// <summary>這個 SKU 的總庫存（所有批號加總的帳面數量）</summary>
		public int TotalStock { get; set; }
		public int ReorderPoint { get; set; }
		public int SafetyStockQty { get; set; }
		public DateTime CreatedDate { get; set; }

		public bool IsExpired => ExpireDate < TaiwanTime.Today;
		public string Level => TotalStock < SafetyStockQty ? "danger" : TotalStock < ReorderPoint ? "low" : "";
		public string LevelText => Level switch { "danger" => "低於安全庫存", "low" => "該補貨", _ => "" };
	}

	/// <summary>庫存異動紀錄的查詢條件，清單與匯出共用</summary>
	public class StockHistoryFilter
	{
		/// <summary>SKU、批號、品牌、商品名稱、異動人員、備註</summary>
		public string? Keyword { get; set; }
		public int? SupplierId { get; set; }

		/// <summary>異動類型，見 StockMovementTypes</summary>
		public string? Type { get; set; }

		/// <summary>異動日期起迄，含當天</summary>
		public DateTime? From { get; set; }
		public DateTime? To { get; set; }
	}

	public class StockHistoryRowDto
	{
		public int StockHistoryId { get; set; }
		public string? SkuCode { get; set; }
		public string? BatchNumber { get; set; }
		public string? BrandName { get; set; }
		public string? ProductName { get; set; }
		public string? ChangeType { get; set; }
		public int BeforeQty { get; set; }
		public int AfterQty { get; set; }
		public DateTime RevisedDate { get; set; }
		public int? ReviserId { get; set; }
		public string? ReviserName { get; set; }
		public string? Remark { get; set; }

		public string TypeText => StockMovementTypes.Text(ChangeType);

		/// <summary>增加是正數、減少是負數</summary>
		public int Change => AfterQty - BeforeQty;
		public string Reviser => AuditInfoDto.Person(ReviserId, ReviserName);
	}
}
