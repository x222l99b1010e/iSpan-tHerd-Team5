namespace tHerdBackend.Core.DTOs.ORD
{
	/// <summary>訂單設定（設定檔的 Orders）</summary>
	public class OrderSettings
	{
		/// <summary>下單後幾天還沒付款就自動取消；0 是不自動取消</summary>
		public int UnpaidCancelDays { get; set; } = 3;
	}
}
