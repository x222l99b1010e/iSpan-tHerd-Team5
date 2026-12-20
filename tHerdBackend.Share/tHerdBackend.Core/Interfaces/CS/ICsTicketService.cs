using Microsoft.AspNetCore.Http;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.CS;

namespace tHerdBackend.Core.Interfaces.CS
{
	/// <summary>客服工單服務層介面</summary>
	public interface ICsTicketService
	{
		/// <summary>依條件查詢工單清單並分頁（後台）；超出範圍的條件會先收回</summary>
		Task<PagedResult<TicketsDto>> SearchAsync(TicketQuery query);

		/// <summary>查詢列用的問題分類</summary>
		Task<IReadOnlyList<TicketCategoryOption>> GetCategoryOptionsAsync();

		/// <summary>
		/// 建立新工單。會員編號與優先順序由伺服器決定，不採用表單的值；
		/// 欄位不合法時丟 UserFacingException。附件上傳失敗只記 log，工單照樣建立。
		/// </summary>
		Task<int> CreateAsync(TicketIn input, IFormFile? image, int? userNumberId, string? accountEmail);

		/// <summary>查單筆工單（後台）</summary>
		Task<TicketOut?> GetTicketByIdAsync(int ticketId);

		/// <summary>查單筆工單，只回傳屬於該會員的工單</summary>
		Task<TicketOut?> GetTicketForUserAsync(int ticketId, int userNumberId);

		/// <summary>工單對話紀錄，只回傳屬於該會員的工單；不是自己的回 null</summary>
		Task<IEnumerable<TicketMessageDto>?> GetMessagesForUserAsync(int ticketId, int userNumberId);

		/// <summary>取得某會員工單清單</summary>
		Task<IEnumerable<TicketsDto>> GetByUserIdAsync(int userNumberId);

		/// <summary>
		/// 客服回覆：過濾 HTML 後存檔、狀態改成已回覆，再寄信通知。
		/// 工單不存在或內容不合法時丟 UserFacingException；回傳是否寄信成功。
		/// </summary>
		Task<bool> AddReplyAsync(int ticketId, string replyHtml);
	}
}
