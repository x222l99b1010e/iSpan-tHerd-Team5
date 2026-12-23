namespace tHerdBackend.Core.DTOs.CS
{
	/// <summary>
	/// 儀表板四個數字。營收 = 已付款訂單的小計 − 折扣 + 運費，依下單日計算；
	/// 整個儀表板與匯出檔都用這個算法。
	/// </summary>
	public class DashboardKpiDto
	{
		public decimal Revenue { get; set; }
		public int Orders { get; set; }
		public int Units { get; set; }
		public decimal AverageOrder => Orders == 0 ? 0 : Math.Round(Revenue / Orders, 0);
	}

	/// <summary>某一天的營收與訂單數</summary>
	public class DashboardDailyDto
	{
		public DateTime Date { get; set; }
		public decimal Revenue { get; set; }
		public int Orders { get; set; }
	}

	/// <summary>逐日走勢與區間數字；Previous 開頭的欄位只在開啟同期比較時有值</summary>
	public class DashboardOverviewDto
	{
		public string[] Labels { get; set; } = [];
		public decimal[] Revenue { get; set; } = [];
		public int[] Orders { get; set; } = [];
		public DashboardKpiDto Kpi { get; set; } = new();
		public decimal[]? PreviousRevenue { get; set; }
		public int[]? PreviousOrders { get; set; }
		public DashboardKpiDto? PreviousKpi { get; set; }
	}

	/// <summary>單一商品在區間內的銷售；商品金額 = 單價 × 數量，不含折扣與運費</summary>
	public class DashboardProductSalesDto
	{
		public string ProductCode { get; set; } = "";
		public string ProductName { get; set; } = "";
		public string? CategoryCode { get; set; }
		public string? CategoryName { get; set; }
		public int Qty { get; set; }
		public decimal Amount { get; set; }
	}

	public class DashboardTopProductDto
	{
		public int Rank { get; set; }
		public string ProductCode { get; set; } = "";
		public string ProductName { get; set; } = "";
		public string CategoryName { get; set; } = "";
		public int Qty { get; set; }
		public decimal Amount { get; set; }
		/// <summary>佔目前篩選範圍商品金額的百分比</summary>
		public decimal Share { get; set; }
	}

	public class DashboardCategorySalesDto
	{
		public string Code { get; set; } = "";
		public string Name { get; set; } = "";
		public decimal Amount { get; set; }
	}

	public class DashboardSalesDto
	{
		public List<DashboardTopProductDto> Products { get; set; } = [];
		public List<DashboardCategorySalesDto> Categories { get; set; } = [];
	}

	public class DashboardMemberDto
	{
		public int UserNumberId { get; set; }
		public int Orders { get; set; }
		public decimal Total { get; set; }
		public decimal Average { get; set; }
	}

	public class DashboardLogisticsDto
	{
		public string Name { get; set; } = "";
		public int Orders { get; set; }
		public decimal AverageShippingFee { get; set; }
		public decimal Revenue { get; set; }
	}

	/// <summary>需要處理的異常筆數</summary>
	public class DashboardIssuesDto
	{
		public int NegativeStockSkus { get; set; }
		public int MismatchedInvoices { get; set; }
		public int ExpiringBatches { get; set; }
	}
}
