using System;

namespace tHerdBackend.ORD.Rcl.Areas.ORD.ViewModels
{
	/// <summary>
	/// 退換貨列表的一列
	/// </summary>
	public class ReturnListVM
	{
		/// <summary>申請單編號</summary>
		public int ReturnRequestId { get; set; }

		/// <summary>訂單號碼</summary>
		public string OrderNo { get; set; } = "";

		/// <summary>申請類型代碼（refund／reship）</summary>
		public string TypeName { get; set; } = "";

		/// <summary>退換範圍代碼（order／items）</summary>
		public string ScopeName { get; set; } = "";

		/// <summary>狀態代碼（pending／review／refunding／reshipping／done／rejected）</summary>
		public string StatusName { get; set; } = "";

		/// <summary>建立時間</summary>
		public DateTime CreatedDate { get; set; }
	}
}
