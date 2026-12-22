using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Web_Datatables;

namespace tHerdBackend.Core.Interfaces.CS
{
	/// <summary>後台客服工單：查詢、回覆、結案。每個動作都會寫進處理紀錄</summary>
	public interface ICsTicketAdminService
	{
		/// <summary>查詢列的問題分類，含停用的，舊工單可能還掛在上面</summary>
		Task<List<FaqCategoryOptionDto>> GetCategoriesAsync(CancellationToken ct = default);

		Task<(int Total, int Filtered, List<TicketRowDto> Rows, Dictionary<string, int> Counts)> GetListAsync(TicketFilter filter, ListQuery list, CancellationToken ct = default);
		Task<TicketDetailsDto?> GetDetailsAsync(int id, CancellationToken ct = default);

		/// <summary>存下回覆、改成已回覆，再寄信給客戶。信沒寄出去時回覆仍然存著，訊息會說明</summary>
		Task<(string Message, List<FieldError> Errors)> ReplyAsync(TicketReplyDto form, int userId, CancellationToken ct = default);

		/// <summary>把最後一則客服回覆再寄一次</summary>
		Task<string> ResendAsync(int id, int userId, CancellationToken ct = default);

		Task CloseAsync(int id, int userId, CancellationToken ct = default);
		Task ReopenAsync(int id, int userId, CancellationToken ct = default);
	}
}
