using tHerdBackend.Core.DTOs.CS;

namespace tHerdBackend.Infra.Repositories.Interfaces.CS
{
	public interface ICsTicketRepository
	{
		Task<IEnumerable<TicketsDto>> GetAllAsync();

		/// <summary>建立工單、第一筆歷程與第一則訊息（同一次存檔）。dto 須已檢查過。</summary>
		Task<int> CreateAsync(TicketIn dto);

		Task AddHistoryAsync(int ticketId, string action, int? fromAssigneeId, int? toAssigneeId,
							byte? oldStatus, byte? newStatus, string note, int changedBy);

		/// <summary>新增客服回覆並把狀態改成已回覆（同一次存檔）；工單不存在時回 false。</summary>
		Task<bool> AddReplyAsync(int ticketId, string messageHtml);

		Task UpdateImgIdAsync(int ticketId, int fileId);
		Task<IEnumerable<TicketsDto>> GetByUserIdAsync(int userId, int max);
		Task<TicketOut?> GetByIdAsync(int ticketId);
		Task<IEnumerable<TicketMessageDto>> GetMessagesAsync(int ticketId);
		Task<bool> IsActiveCategoryAsync(int categoryId);
	}
}
