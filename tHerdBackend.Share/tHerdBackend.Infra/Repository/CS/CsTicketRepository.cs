using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Infra.Models;
using tHerdBackend.Infra.Repositories.Interfaces.CS;

namespace tHerdBackend.Infra.Repositories.CS
{
	/// <summary>
	/// 客服工單 Repository：負責資料庫 CRUD 與資料映射（DTO）。
	/// 狀態、優先順序的文字一律用 TicketCodes 對照，前後台一致。
	/// </summary>
	public class CsTicketRepository : ICsTicketRepository
	{
		private readonly tHerdDBContext _db;

		public CsTicketRepository(tHerdDBContext db)
		{
			_db = db;
		}

		// 後台：依條件查詢工單清單，只撈目前這一頁
		public async Task<PagedResult<TicketsDto>> SearchAsync(TicketQuery query)
		{
			var tickets = _db.CsTickets.AsNoTracking();

			if (query.Keyword is { } keyword)
			{
				// 純數字時順便比對工單編號與會員編號
				int? number = int.TryParse(keyword, out var parsed) ? parsed : null;
				tickets = tickets.Where(t => t.Subject.Contains(keyword) || t.Email.Contains(keyword)
					|| (number != null && (t.TicketId == number || t.UserId == number)));
			}

			if (query.CategoryId is { } categoryId)
				tickets = categoryId == 0
					? tickets.Where(t => t.CategoryId == null)
					: tickets.Where(t => t.CategoryId == categoryId);

			if (query.Status == TicketCodes.StatusPending)
				tickets = tickets.Where(t => t.Status == 0 || t.Status == TicketCodes.StatusPending);
			else if (query.Status is { } status)
				tickets = tickets.Where(t => t.Status == status);

			if (query.DateFrom is { } from)
				tickets = tickets.Where(t => t.CreatedDate >= from);
			// 迄日含整天；DateTime 上限再加一天會溢位，那種情況等於不設迄日
			if (query.DateTo is { } to && to < DateTime.MaxValue.Date)
			{
				var next = to.AddDays(1);
				tickets = tickets.Where(t => t.CreatedDate < next);
			}

			var total = await tickets.CountAsync();
			var lastPage = Math.Max(1, (int)Math.Ceiling(total / (double)query.PageSize));
			var page = Math.Min(query.Page, lastPage);

			var rows = await (
				from t in tickets
				join c in _db.CsFaqCategories on t.CategoryId equals c.CategoryId into cat
				from c in cat.DefaultIfEmpty()
				orderby t.CreatedDate descending, t.TicketId descending
				select new
				{
					t.TicketId,
					t.UserId,
					t.Email,
					t.Subject,
					CategoryName = c.CategoryName,
					t.Status,
					t.Priority,
					t.CreatedDate
				}
			).Skip((page - 1) * query.PageSize).Take(query.PageSize).ToListAsync();

			var items = rows.Select(x => new TicketsDto
			{
				TicketId = x.TicketId,
				UserId = x.UserId,
				Email = x.Email,
				Subject = x.Subject,
				CategoryName = x.CategoryName ?? "未分類",
				StatusText = TicketCodes.StatusText(x.Status),
				PriorityText = TicketCodes.PriorityText(x.Priority),
				CreatedDate = x.CreatedDate
			});

			return new PagedResult<TicketsDto>(items, total, page, query.PageSize);
		}

		public async Task<IReadOnlyList<TicketCategoryOption>> GetCategoryOptionsAsync()
			=> await _db.CsFaqCategories.AsNoTracking()
				.OrderBy(c => c.OrderSeq).ThenBy(c => c.CategoryId)
				.Select(c => new TicketCategoryOption(c.CategoryId, c.CategoryName))
				.ToListAsync();

		// 前台：建立新客服工單（主表、第一筆歷程、第一則訊息一次存檔）
		public async Task<int> CreateAsync(TicketIn dto)
		{
			var now = DateTime.Now;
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

		// 前台：取得該會員的工單清單（最多 max 筆）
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

		// 新增歷程紀錄（轉單、狀態變更）
		public async Task AddHistoryAsync(int ticketId, string action, int? fromAssigneeId, int? toAssigneeId,
										  byte? oldStatus, byte? newStatus, string note, int changedBy)
		{
			_db.CsTicketHistories.Add(new CsTicketHistory
			{
				TicketId = ticketId,
				Action = action,
				FromAssigneeId = fromAssigneeId,
				ToAssigneeId = toAssigneeId,
				OldStatus = oldStatus,
				NewStatus = newStatus,
				Note = note,
				ChangedBy = changedBy,
				ChangedDate = DateTime.Now
			});
			await _db.SaveChangesAsync();
		}

		// 客服回覆：訊息與狀態一次存檔
		public async Task<bool> AddReplyAsync(int ticketId, string messageHtml)
		{
			var ticket = await _db.CsTickets.FirstOrDefaultAsync(t => t.TicketId == ticketId);
			if (ticket == null) return false;

			var now = DateTime.Now;
			_db.CsTicketMessages.Add(new CsTicketMessage
			{
				TicketId = ticketId,
				SenderType = TicketCodes.SenderStaff,
				MessageText = messageHtml,
				CreatedDate = now
			});

			ticket.Status = TicketCodes.StatusReplied;
			ticket.RevisedDate = now;
			await _db.SaveChangesAsync();
			return true;
		}

		// 更新附件圖片的 FileId（有上傳時用）
		public async Task UpdateImgIdAsync(int ticketId, int fileId)
		{
			var ticket = await _db.CsTickets.FirstOrDefaultAsync(t => t.TicketId == ticketId);
			if (ticket == null) return;

			ticket.ImgId = fileId;
			await _db.SaveChangesAsync();
		}

		// 取得單筆工單的留言清單（前台、後台共用）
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
