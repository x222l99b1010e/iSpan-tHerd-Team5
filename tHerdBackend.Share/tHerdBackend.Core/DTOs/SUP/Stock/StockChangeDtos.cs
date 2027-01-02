namespace tHerdBackend.Core.DTOs.SUP.Stock
{
	/// <summary>建立新批號入庫</summary>
	public class StockInDto
	{
		public int SkuId { get; set; }
		public int Qty { get; set; }

		/// <summary>Purchase 或 Adjust</summary>
		public string Type { get; set; } = StockMovementTypes.Purchase;
		public DateTime? ManufactureDate { get; set; }
		public DateTime? ExpireDate { get; set; }
		public string? Remark { get; set; }
	}

	/// <summary>一項訂單明細要出庫或加回的數量</summary>
	/// <param name="Remark">這一項自己的異動備註，一次處理好幾張訂單時用；沒有就用整批的備註</param>
	public sealed record OrderStockLine(int OrderItemId, int SkuId, int Qty, string? Remark = null);

	/// <summary>一次異動動到的批號與結果</summary>
	public class StockChangeDto
	{
		/// <summary>異動後這個 SKU 的總庫存</summary>
		public int TotalStock { get; set; }
		public List<StockBatchChangeDto> Batches { get; } = new();
	}

	public record StockBatchChangeDto(string BatchNumber, int Before, int After);

	/// <summary>匯入檔的一列。檔案內容就看得出問題時 Error 有值，匯入時和其他問題一起回報</summary>
	public class StockImportRowDto
	{
		/// <summary>檔案中的列號</summary>
		public int Row { get; set; }
		public string SkuCode { get; set; } = string.Empty;
		public int Qty { get; set; }
		public DateTime? ManufactureDate { get; set; }
		public DateTime? ExpireDate { get; set; }
		public string? Remark { get; set; }
		public string? Error { get; set; }
	}
}
