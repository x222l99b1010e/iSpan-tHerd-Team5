using tHerdBackend.Core.DTOs.CS;

namespace tHerdBackend.Infra.Repositories.Interfaces.CS
{
	public interface ICsTicketRepository
	{
		/// <summary>建立工單、第一筆歷程與第一則訊息（同一次存檔）。dto 須已檢查過。</summary>
		Task<int> CreateAsync(TicketIn dto);

		Task UpdateImgIdAsync(int ticketId, int fileId);
		Task<IEnumerable<TicketsDto>> GetByUserIdAsync(int userId, int max);
		Task<TicketOut?> GetByIdAsync(int ticketId);
		Task<IEnumerable<TicketMessageDto>> GetMessagesAsync(int ticketId);
		Task<bool> IsActiveCategoryAsync(int categoryId);
	}
}
