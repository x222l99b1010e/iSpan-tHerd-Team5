using Microsoft.AspNetCore.Http;
using tHerdBackend.Core.DTOs.CS;

namespace tHerdBackend.Core.Interfaces.CS
{
	/// <summary>會員與訪客在前台建立、查詢的客服工單</summary>
	public interface ICsTicketService
	{
		/// <summary>
		/// 建立新工單。會員編號與優先順序由伺服器決定，不採用表單的值；
		/// 欄位不合法時丟 UserFacingException。附件上傳失敗只記 log，工單照樣建立。
		/// </summary>
		Task<int> CreateAsync(TicketIn input, IFormFile? image, int? userNumberId, string? accountEmail);

		/// <summary>查單筆工單，只回傳屬於該會員的工單</summary>
		Task<TicketOut?> GetTicketForUserAsync(int ticketId, int userNumberId);

		/// <summary>工單對話紀錄，只回傳屬於該會員的工單；不是自己的回 null</summary>
		Task<IEnumerable<TicketMessageDto>?> GetMessagesForUserAsync(int ticketId, int userNumberId);

		/// <summary>取得某會員工單清單</summary>
		Task<IEnumerable<TicketsDto>> GetByUserIdAsync(int userNumberId);
	}
}
