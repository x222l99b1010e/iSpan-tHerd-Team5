using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Web_Datatables;

namespace tHerdBackend.Core.Interfaces.ORD
{
	/// <summary>後台的訂單管理，以及會員與系統取消訂單。狀態一律從這裡改，才會一起處理出貨單號、送達日、庫存與優惠券</summary>
	public interface IOrderAdminService
	{
		Task<OrderStatusOptions> GetOptionsAsync(CancellationToken ct = default);

		Task<(int Total, int Filtered, List<OrderRowDto> Rows)> GetListAsync(OrderFilter filter, ListQuery list, CancellationToken ct = default);

		/// <summary>照傳入的編號順序回傳；找不到的略過</summary>
		Task<List<OrderDetailsDto>> GetDetailsAsync(IReadOnlyCollection<int> orderIds, CancellationToken ct = default);

		/// <summary>改一張訂單的狀態；不合理的轉換、改成已付款沒有寫原因時丟 UserFacingException。回傳給使用者看的結果</summary>
		Task<string> ChangeStatusAsync(OrderStatusChangeDto change, int userId, CancellationToken ct = default);

		/// <summary>批次修改：能改的改掉，不能改的列出原因</summary>
		Task<OrderBulkResultDto> ChangeStatusAsync(OrderBulkStatusDto change, int userId, CancellationToken ct = default);

		/// <summary>
		/// 取消超過付款期限（OrderSettings.UnpaidCancelDays）還沒付款、也還沒出貨的訂單，庫存與優惠券照一般取消處理。
		/// 取消前先向綠界確認沒有付款；查得到收款紀錄的不取消，留給人員確認。回傳取消幾張
		/// </summary>
		Task<int> CancelOverdueAsync(CancellationToken ct = default);

		/// <summary>
		/// 會員取消自己還沒付款的訂單，取消前先向綠界確認沒有付款。
		/// 不是本人的訂單、已經付款，或現在問不到付款結果時丟 UserFacingException。回傳給會員看的說明
		/// </summary>
		Task<string> CancelUnpaidAsync(int orderId, int userNumberId, CancellationToken ct = default);

		/// <summary>
		/// 向綠界再確認剛取消的訂單。取消時付款頁可能還開著，之後刷卡成功又漏接通知，就沒有人知道要退款。
		/// 查到付款的會開退款工單。回傳有幾張
		/// </summary>
		Task<int> RecheckCancelledAsync(CancellationToken ct = default);

		/// <summary>前台的會員訂單裡要不要看得到這張訂單</summary>
		Task SetVisibleAsync(int orderId, bool visible, CancellationToken ct = default);
	}
}
