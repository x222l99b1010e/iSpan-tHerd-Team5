using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;
using tHerdBackend.Infra.Repositories.Interfaces.CS;

namespace tHerdBackend.Infra.Repositories.CS
{
	/// <summary>
	/// 前台客服工單的資料存取。狀態、優先順序的文字一律用 TicketCodes 對照，前後台一致。
	/// </summary>
	public class CsTicketRepository : ICsTicketRepository
	{
		private readonly tHerdDBContext _db;

		public CsTicketRepository(tHerdDBContext db)
		{
			_db = db;
		}

		// 建立工單（主表、第一筆歷程、第一則訊息一次存檔）
		public async Task<int> CreateAsync(TicketIn dto)
		{
			var now = TaiwanTime.Now;
			var entity = new CsTicket
			{
				UserId = dto.UserId > 0 ? dto.UserId : null,
				CategoryId = dto.CategoryId > 0 ? dto.CategoryId : null,
				Subject = dto.Subject,
				Email = dto.Email,
				Status = TicketCodes.StatusPending,
				Priority = dto.Priority,
				CreatedDate = now
			};

			entity.CsTicketHistories.Add(new CsTicketHistory
			{
				Action = "建立",
				OldStatus = null,
				NewStatus = (byte)TicketCodes.StatusPending,
				Note = "使用者建立工單",
				ChangedBy = dto.UserId, // 訪客為 0
				ChangedDate = now
			});

			entity.CsTicketMessages.Add(new CsTicketMessage
			{
				SenderType = TicketCodes.SenderCustomer,
				MessageText = dto.MessageText,
				CreatedDate = now
			});

			_db.CsTickets.Add(entity);
			await _db.SaveChangesAsync();
			return entity.TicketId;
		}

		// 單筆工單詳情（含第一則客戶留言）
		public async Task<TicketOut?> GetByIdAsync(int ticketId)
		{
			var row = await (
				from t in _db.CsTickets.AsNoTracking()
				join c in _db.CsFaqCategories on t.CategoryId equals c.CategoryId into cat
				from c in cat.DefaultIfEmpty()
				where t.TicketId == ticketId
				select new
				{
					t.TicketId,
					t.UserId,
					t.Subject,
					CategoryName = c.CategoryName,
					t.Status,
					t.Priority,
					t.CreatedDate,
					t.Email,
					UserMessage = _db.CsTicketMessages
						.Where(m => m.TicketId == t.TicketId && m.SenderType == TicketCodes.SenderCustomer)
						.OrderBy(m => m.CreatedDate)
						.Select(m => m.MessageText)
						.FirstOrDefault()
				}
			).FirstOrDefaultAsync();

			if (row == null) return null;

			return new TicketOut
			{
				TicketId = row.TicketId,
				UserId = row.UserId,
				Subject = row.Subject,
				CategoryName = row.CategoryName ?? "未分類",
				StatusText = TicketCodes.StatusText(row.Status),
				PriorityText = TicketCodes.PriorityText(row.Priority),
				CreatedDate = row.CreatedDate,
				Email = row.Email,
				UserMessage = row.UserMessage
			};
		}

		// 該會員的工單清單（最多 max 筆）
		public async Task<IEnumerable<TicketsDto>> GetByUserIdAsync(int userId, int max)
		{
			var rows = await (
				from t in _db.CsTickets.AsNoTracking()
				join c in _db.CsFaqCategories on t.CategoryId equals c.CategoryId into cat
				from c in cat.DefaultIfEmpty()
				where t.UserId == userId
				orderby t.CreatedDate descending
				select new
				{
					t.TicketId,
					t.Subject,
					CategoryName = c.CategoryName,
					t.Status,
					t.Priority,
					t.CreatedDate,
					UserMessage = _db.CsTicketMessages
						.Where(m => m.TicketId == t.TicketId && m.SenderType == TicketCodes.SenderCustomer)
						.OrderBy(m => m.CreatedDate)
						.Select(m => m.MessageText)
						.FirstOrDefault()
				}
			).Take(max).ToListAsync();

			return rows.Select(x => new TicketsDto
			{
				TicketId = x.TicketId,
				Subject = x.Subject,
				CategoryName = x.CategoryName ?? "未分類",
				StatusText = TicketCodes.StatusText(x.Status),
				PriorityText = TicketCodes.PriorityText(x.Priority),
				CreatedDate = x.CreatedDate,
				UserMessage = x.UserMessage
			});
		}

		// 更新附件圖片的 FileId（有上傳時用）
		public async Task UpdateImgIdAsync(int ticketId, int fileId)
		{
			var ticket = await _db.CsTickets.FirstOrDefaultAsync(t => t.TicketId == ticketId);
			if (ticket == null) return;

			ticket.ImgId = fileId;
			await _db.SaveChangesAsync();
		}

		// 取得單筆工單的對話
		public async Task<IEnumerable<TicketMessageDto>> GetMessagesAsync(int ticketId)
		{
			return await _db.CsTicketMessages.AsNoTracking()
				.Where(m => m.TicketId == ticketId)
				.OrderBy(m => m.CreatedDate)
				.Select(m => new TicketMessageDto
				{
					MessageId = m.MessageId,
					TicketId = m.TicketId,
					SenderType = m.SenderType,
					MessageText = m.MessageText,
					CreatedDate = m.CreatedDate
				})
				.ToListAsync();
		}

		public Task<bool> IsActiveCategoryAsync(int categoryId)
			=> _db.CsFaqCategories.AsNoTracking().AnyAsync(c => c.CategoryId == categoryId && c.IsActive);
	}
}
