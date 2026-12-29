using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.DTOs;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.Common;

namespace tHerdBackend.Services.CS
{
	/// <summary>前台的客服表單與會員自己的客服紀錄。客服處理工單在 CsTicketAdminService</summary>
	public class TicketService
	{
		private const string NotFound = "找不到這筆客服紀錄";
		private const string ActionCreate = "建立";
		private const string ActionFollowUp = "客戶補充";
		private const int PageSize = 10;
		private const int MaxImageMegaBytes = 5;

		private readonly tHerdDBContext _db;
		private readonly ISysAssetFileService _files;
		private readonly ILogger<TicketService> _logger;

		public TicketService(tHerdDBContext db, ISysAssetFileService files, ILogger<TicketService> logger)
		{
			_db = db;
			_files = files;
			_logger = logger;
		}

		public Task<List<FaqCategoryDto>> GetCategoriesAsync(CancellationToken ct = default)
			=> _db.CsFaqCategories.AsNoTracking()
				.Where(c => c.IsActive)
				.OrderBy(c => c.OrderSeq).ThenBy(c => c.CategoryId)
				.Select(c => new FaqCategoryDto(c.CategoryId, c.CategoryName))
				.ToListAsync(ct);

		/// <summary>建立工單，訪客也可以。圖片沒存成時工單照樣成立，由回傳值告訴客人</summary>
		public async Task<TicketCreatedDto> CreateAsync(TicketFormDto form, IFormFile? image, int? userId, CancellationToken ct = default)
		{
			var subject = Require(form.Subject, "主旨", TicketCodes.SubjectMinLength, TicketCodes.SubjectMaxLength);
			var message = Require(form.Message, "問題描述", TicketCodes.MessageMinLength, TicketCodes.MessageMaxLength);
			if (UserProfileRules.CheckEmail(form.Email) is { } emailError) throw new UserFacingException(emailError);
			if (!await _db.CsFaqCategories.AnyAsync(c => c.CategoryId == form.CategoryId && c.IsActive, ct)) throw new UserFacingException("請選擇問題分類");
			if (image != null) await CheckImageAsync(image, ct);

			var now = TaiwanTime.Now;
			var ticket = new CsTicket
			{
				UserId = userId,
				CategoryId = form.CategoryId,
				Subject = subject,
				Email = form.Email!.Trim(),
				Status = TicketCodes.StatusPending,
				Priority = TicketCodes.PriorityNormal,
				CreatedDate = now,
				CsTicketMessages = [new() { SenderType = TicketCodes.SenderCustomer, MessageText = message, CreatedDate = now }],
				CsTicketHistories = [new() { Action = ActionCreate, NewStatus = TicketCodes.StatusPending, Note = "客戶在前台送出客服表單", ChangedBy = userId ?? 0, ChangedDate = now }]
			};
			_db.CsTickets.Add(ticket);
			await _db.SaveChangesAsync(ct);

			return new TicketCreatedDto(ticket.TicketId, image != null && !await AttachAsync(ticket, image));
		}

		private static string Require(string? value, string label, int min, int max)
		{
			var text = value?.Trim() ?? "";
			return text.Length >= min && text.Length <= max ? text : throw new UserFacingException($"{label}需要 {min}～{max} 字");
		}

		private static async Task CheckImageAsync(IFormFile image, CancellationToken ct)
		{
			if (!AssetUploadRules.Types.TryGetValue(AssetUploadRules.GetExtension(image.FileName), out var type) || !type.IsImage)
				throw new UserFacingException($"附件請用 {AssetUploadRules.ImageFormats} 圖片");
			if (image.Length > MaxImageMegaBytes * 1024 * 1024) throw new UserFacingException($"圖片最多 {MaxImageMegaBytes} MB");
			if (await AssetUploadRules.CheckFileAsync(image, ct) is { } error) throw new UserFacingException(error);
		}

		// 工單已經成立，圖片這一步不因為客人關掉頁面就中斷
		private async Task<bool> AttachAsync(CsTicket ticket, IFormFile image)
		{
			try
			{
				var upload = new AssetFileUploadDto { ModuleId = "CS", ProgId = "Ticket", Meta = [new() { File = image, AltText = $"工單 {ticket.TicketId} 的附件" }] };
				ticket.ImgId = (await _files.UploadAsync(upload, CancellationToken.None)).Files[0].FileId;
				await _db.SaveChangesAsync(CancellationToken.None);
				return true;
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "工單 {TicketId} 的附件沒有存成", ticket.TicketId);
				return false;
			}
		}

		public async Task<PagedResult<TicketSummaryDto>> GetMineAsync(int userId, int page, CancellationToken ct = default)
		{
			var tickets = _db.CsTickets.AsNoTracking().Where(t => t.UserId == userId);
			var total = await tickets.CountAsync(ct);
			page = Paging.Clamp(page, total, PageSize);
			var rows = await tickets
				.OrderByDescending(t => t.CreatedDate).ThenByDescending(t => t.TicketId)
				.Skip((page - 1) * PageSize).Take(PageSize)
				.Select(t => new
				{
					t.TicketId,
					t.Subject,
					t.Category.CategoryName,
					t.Status,
					t.CreatedDate,
					Last = t.CsTicketMessages.OrderByDescending(m => m.CreatedDate).ThenByDescending(m => m.MessageId)
						.Select(m => new { m.SenderType, m.MessageText }).FirstOrDefault()
				})
				.ToListAsync(ct);
			return new PagedResult<TicketSummaryDto>(rows.Select(t =>
			{
				var isStaff = t.Last?.SenderType == TicketCodes.SenderStaff;
				return new TicketSummaryDto(t.TicketId, t.Subject, CategoryName(t.CategoryName), t.Status, TicketCodes.StatusText(t.Status), t.CreatedDate,
					isStaff ? HtmlWhitelist.ToText(t.Last!.MessageText) : t.Last?.MessageText, isStaff);
			}), total, page, PageSize);
		}

		/// <summary>只查得到自己的</summary>
		public async Task<TicketViewDto?> FindMineAsync(int ticketId, int userId, CancellationToken ct = default)
		{
			var ticket = await _db.CsTickets.AsNoTracking()
				.Where(t => t.TicketId == ticketId && t.UserId == userId)
				.Select(t => new
				{
					t.Subject,
					t.Category.CategoryName,
					t.Status,
					t.CreatedDate,
					t.Img.FileUrl,
					Messages = t.CsTicketMessages.OrderBy(m => m.CreatedDate).ThenBy(m => m.MessageId)
						.Select(m => new { m.MessageId, m.SenderType, m.MessageText, m.CreatedDate }).ToList()
				})
				.FirstOrDefaultAsync(ct);
			return ticket == null ? null : new TicketViewDto
			{
				TicketId = ticketId,
				Subject = ticket.Subject,
				CategoryName = CategoryName(ticket.CategoryName),
				StatusCode = ticket.Status,
				Status = TicketCodes.StatusText(ticket.Status),
				CreatedDate = ticket.CreatedDate,
				ImageUrl = ticket.FileUrl != null && SafeLink.IsAllowed(ticket.FileUrl) ? ticket.FileUrl : null,
				CanReply = ticket.Status != TicketCodes.StatusClosed,
				Messages = ticket.Messages.ConvertAll(m =>
				{
					var isStaff = m.SenderType == TicketCodes.SenderStaff;
					return new TicketMessageDto(m.MessageId, isStaff, isStaff ? HtmlWhitelist.Sanitize(m.MessageText) : m.MessageText, m.CreatedDate);
				})
			};
		}

		/// <summary>會員在同一張工單補充說明，工單回到待處理讓客服看到</summary>
		public Task FollowUpAsync(int ticketId, int userId, string? message, CancellationToken ct = default)
		{
			var text = Require(message, "內容", 1, TicketCodes.MessageMaxLength);
			return _db.InTransactionAsync(async () =>
			{
				var ticket = await _db.CsTickets.FromSql($"SELECT * FROM CS_Ticket WITH (UPDLOCK) WHERE TicketId = {ticketId} AND UserId = {userId}").FirstOrDefaultAsync(ct)
					?? throw new UserFacingException(NotFound);
				if (ticket.Status == TicketCodes.StatusClosed) throw new UserFacingException("這筆紀錄已經結案，還有問題請重新填一張客服表單");

				var now = TaiwanTime.Now;
				_db.CsTicketMessages.Add(new CsTicketMessage { TicketId = ticketId, SenderType = TicketCodes.SenderCustomer, MessageText = text, CreatedDate = now });
				_db.CsTicketHistories.Add(new CsTicketHistory
				{
					TicketId = ticketId,
					Action = ActionFollowUp,
					OldStatus = (byte)ticket.Status,
					NewStatus = TicketCodes.StatusPending,
					ChangedBy = userId,
					ChangedDate = now
				});
				ticket.Status = TicketCodes.StatusPending;
				ticket.RevisedDate = now;
				return await _db.SaveChangesAsync(ct);
			}, ct);
		}

		private static string CategoryName(string? name) => name ?? "未分類";
	}
}
