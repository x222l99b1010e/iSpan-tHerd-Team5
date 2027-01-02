using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Net;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.CS;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.Common;

namespace tHerdBackend.Services.CS
{
	public class CsTicketAdminService : ICsTicketAdminService
	{
		private const string NotFound = "找不到這張工單，請重新整理";
		private const string Guest = "訪客";
		private const string ActionReply = "回覆";
		private const string ActionMail = "寄送通知信";
		private const string ActionClose = "結案";
		private const string ActionReopen = "重新開啟";

		private readonly tHerdDBContext _db;
		private readonly IEmailSender _email;
		private readonly ILogger<CsTicketAdminService> _logger;

		public CsTicketAdminService(tHerdDBContext db, IEmailSender email, ILogger<CsTicketAdminService> logger)
		{
			_db = db;
			_email = email;
			_logger = logger;
		}

		#region 查詢

		public Task<List<FaqCategoryOptionDto>> GetCategoriesAsync(CancellationToken ct = default)
			=> _db.CsFaqCategories.AsNoTracking()
				.OrderBy(c => c.OrderSeq).ThenBy(c => c.CategoryId)
				.Select(c => new FaqCategoryOptionDto(c.CategoryId, c.CategoryName, c.IsActive))
				.ToListAsync(ct);

		public async Task<(int Total, int Filtered, List<TicketRowDto> Rows, Dictionary<string, int> Counts)> GetListAsync(TicketFilter filter, ListQuery list, CancellationToken ct = default)
		{
			var tickets = _db.CsTickets.AsNoTracking();
			var total = await tickets.CountAsync(ct);
			tickets = Search(tickets, filter);

			var found = await tickets.GroupBy(t => t.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
			var counts = TicketFilter.Tabs.ToDictionary(t => t.Value, t => found.Where(g => t.Value == TicketFilter.All || TabOf(g.Status) == t.Value).Sum(g => g.Count));
			tickets = filter.Tab switch
			{
				TicketFilter.Pending => tickets.Where(t => t.Status != TicketCodes.StatusReplied && t.Status != TicketCodes.StatusClosed),
				TicketFilter.Replied => tickets.Where(t => t.Status == TicketCodes.StatusReplied),
				TicketFilter.Closed => tickets.Where(t => t.Status == TicketCodes.StatusClosed),
				_ => tickets
			};

			var sorted = list.SortBy switch
			{
				"ticketId" => tickets.Sort(t => t.TicketId, list.Descending),
				"priority" => tickets.Sort(t => t.Priority, list.Descending),
				_ => tickets.Sort(t => t.CreatedDate, list.SortBy != "createdDate" || list.Descending)
			};
			var rows = await sorted.ThenByDescending(t => t.TicketId)
				.Skip(list.Start).Take(list.Length)
				.Select(t => new
				{
					t.TicketId,
					t.Subject,
					Category = t.Category.CategoryName,
					t.UserId,
					Name = _db.AspNetUsers.Where(u => u.UserNumberId == t.UserId).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
					t.Email,
					t.Priority,
					t.Status,
					t.ImgId,
					t.CreatedDate
				})
				.ToListAsync(ct);
			return (total, counts[filter.Tab is { } tab && counts.ContainsKey(tab) ? tab : TicketFilter.All], rows.ConvertAll(t => new TicketRowDto
			{
				TicketId = t.TicketId,
				Subject = t.Subject,
				Category = t.Category,
				Customer = CustomerName(t.UserId, t.Name),
				Email = t.Email,
				Priority = TicketCodes.PriorityText(t.Priority),
				Status = TabOf(t.Status),
				HasImage = t.ImgId != null,
				CreatedDate = t.CreatedDate
			}), counts);
		}

		private IQueryable<CsTicket> Search(IQueryable<CsTicket> tickets, TicketFilter filter)
		{
			var keyword = filter.Keyword?.Trim();
			if (!string.IsNullOrEmpty(keyword))
			{
				// 輸入數字時也比對工單編號與會員編號
				int? number = int.TryParse(keyword, out var parsed) ? parsed : null;
				var name = keyword.Replace(" ", "");
				tickets = tickets.Where(t => t.Subject.Contains(keyword) || t.Email.Contains(keyword)
					|| (number != null && (t.TicketId == number || t.UserId == number))
					|| _db.AspNetUsers.Any(u => u.UserNumberId == t.UserId && (u.LastName + u.FirstName).Contains(name)));
			}
			if (filter.CategoryId is { } categoryId)
				tickets = categoryId == 0 ? tickets.Where(t => t.CategoryId == null) : tickets.Where(t => t.CategoryId == categoryId);
			if (filter.From is { } from) tickets = tickets.Where(t => t.CreatedDate >= from.Date);
			// 迄日當天整天都算
			if (filter.To is { } to) tickets = tickets.Where(t => t.CreatedDate.Date <= to.Date);
			return tickets;
		}

		// 0 是早期資料，視同待處理
		private static string TabOf(int status) => status switch
		{
			TicketCodes.StatusReplied => TicketFilter.Replied,
			TicketCodes.StatusClosed => TicketFilter.Closed,
			_ => TicketFilter.Pending
		};

		private static string CustomerName(int? userId, string? name) => userId is > 0 ? $"{name ?? "找不到會員"}（{userId}）" : Guest;

		public async Task<TicketDetailsDto?> GetDetailsAsync(int id, CancellationToken ct = default)
		{
			var ticket = await _db.CsTickets.AsNoTracking()
				.Where(t => t.TicketId == id)
				.Select(t => new { Row = t, Category = t.Category.CategoryName, t.Img.FileUrl })
				.FirstOrDefaultAsync(ct);
			if (ticket == null) return null;

			var messages = await _db.CsTicketMessages.AsNoTracking().Where(m => m.TicketId == id).OrderBy(m => m.CreatedDate).ThenBy(m => m.MessageId).ToListAsync(ct);
			var histories = await _db.CsTicketHistories.AsNoTracking().Where(h => h.TicketId == id).OrderBy(h => h.ChangedDate).ThenBy(h => h.HistoryId).ToListAsync(ct);

			var row = ticket.Row;
			var people = histories.Select(h => h.ChangedBy).Append(row.UserId ?? 0).Distinct().ToList();
			var users = await _db.AspNetUsers.AsNoTracking()
				.Where(u => people.Contains(u.UserNumberId))
				.Select(u => new { u.UserNumberId, Name = u.LastName + u.FirstName, u.Email })
				.ToDictionaryAsync(u => u.UserNumberId, ct);
			string NameOf(int number) => users.GetValueOrDefault(number)?.Name ?? (number != 0 ? $"編號 {number}" : row.UserId == null ? Guest : AuditInfoDto.Person(AuditInfoDto.SystemUserId, null));

			// 訊息本身沒有記是誰回的，回覆和處理紀錄是同時寫入的，用時間對得上
			var repliers = histories.Where(h => h.Action == ActionReply).GroupBy(h => h.ChangedDate).ToDictionary(g => g.Key, g => NameOf(g.First().ChangedBy));
			var member = row.UserId is { } userId ? users.GetValueOrDefault(userId) : null;
			var customer = CustomerName(row.UserId, member?.Name);
			var openings = OpeningTimes(histories);
			return new TicketDetailsDto
			{
				HasReply = messages.Any(m => m.SenderType == TicketCodes.SenderStaff && !openings.Contains(m.CreatedDate)),
				TicketId = id,
				Subject = row.Subject,
				Category = ticket.Category,
				Customer = customer,
				IsMember = member != null,
				Email = MailAddress(row.Email, member?.Email),
				Priority = TicketCodes.PriorityText(row.Priority),
				Status = row.Status,
				ImageUrl = ticket.FileUrl != null && SafeLink.IsAllowed(ticket.FileUrl) ? ticket.FileUrl : null,
				CreatedDate = row.CreatedDate,
				Messages = messages.ConvertAll(m =>
				{
					var isStaff = m.SenderType == TicketCodes.SenderStaff;
					return new TicketConversationDto
					{
						MessageId = m.MessageId,
						IsStaff = isStaff,
						Sender = isStaff ? repliers.GetValueOrDefault(m.CreatedDate, "客服") : customer,
						Text = isStaff ? HtmlWhitelist.Sanitize(m.MessageText) : m.MessageText,
						CreatedDate = m.CreatedDate
					};
				}),
				Histories = histories.ConvertAll(h => new TicketHistoryRowDto(h.Action, h.Note, NameOf(h.ChangedBy), h.ChangedDate))
			};
		}

		/// <summary>系統開單的時間。開單時寫給客戶的那一則和處理紀錄是同時寫入的</summary>
		private static HashSet<DateTime> OpeningTimes(IEnumerable<CsTicketHistory> histories)
			=> histories.Where(h => h.Action == RefundTickets.ActionOpen && h.ChangedBy == AuditInfoDto.SystemUserId).Select(h => h.ChangedDate).ToHashSet();

		// 刪除帳戶後留下的假信箱寄不到人，工單上抄到的也一樣
		private static string? MailAddress(string? ticketEmail, string? accountEmail)
			=> new[] { ticketEmail, accountEmail }
				.FirstOrDefault(email => !string.IsNullOrWhiteSpace(email) && !UserProfileRules.IsDeletedEmail(email.Trim()))?.Trim();

		#endregion

		#region 處理

		public async Task<(string Message, List<FieldError> Errors)> ReplyAsync(TicketReplyDto form, int userId, CancellationToken ct = default)
		{
			var errors = new List<FieldError>();
			var html = "";
			if ((form.ReplyHtml?.Length ?? 0) > TicketCodes.ReplyMaxLength)
			{
				errors.Add(new FieldError(nameof(form.ReplyHtml), $"回覆內容太長，最多 {TicketCodes.ReplyMaxLength:N0} 字（含格式）"));
			}
			else
			{
				html = HtmlWhitelist.Sanitize(form.ReplyHtml);
				if (HtmlWhitelist.ToText(html).Length == 0) errors.Add(new FieldError(nameof(form.ReplyHtml), "請填回覆內容"));
			}
			if (errors.Count > 0) return ("", errors);

			await _db.InTransactionAsync(async () =>
			{
				var ticket = await LockAsync(form.TicketId, ct);
				if (ticket.Status == TicketCodes.StatusClosed) throw new UserFacingException("這張工單已經結案，要回覆請先重新開啟");
				if ((await _db.CsTicketMessages.Where(m => m.TicketId == form.TicketId).MaxAsync(m => (int?)m.MessageId, ct) ?? 0) != form.LastMessageId)
					throw new UserFacingException("這張工單剛有新的回覆。請先複製您寫的內容，重新打開看過再回覆");

				var now = TaiwanTime.Now;
				_db.CsTicketMessages.Add(new CsTicketMessage { TicketId = form.TicketId, SenderType = TicketCodes.SenderStaff, MessageText = html, CreatedDate = now });
				ChangeStatus(ticket, TicketCodes.StatusReplied, ActionReply, userId, now);
				return await _db.SaveChangesAsync(ct);
			}, ct);

			// 回覆已經存好了，後面寄信不能因為使用者關掉頁面就中斷
			var failure = await MailReplyAsync(form.TicketId, html, userId);
			return (failure == null ? "回覆已儲存並寄給客戶" : $"回覆已儲存，但是信沒有寄出去：\n{failure}", errors);
		}

		public async Task<string> ResendAsync(int id, int userId, CancellationToken ct = default)
		{
			var histories = await _db.CsTicketHistories.AsNoTracking().Where(h => h.TicketId == id && h.Action == RefundTickets.ActionOpen).ToListAsync(ct);
			var openings = OpeningTimes(histories);
			var reply = await _db.CsTicketMessages.AsNoTracking()
				.Where(m => m.TicketId == id && m.SenderType == TicketCodes.SenderStaff && !openings.Contains(m.CreatedDate))
				.OrderByDescending(m => m.CreatedDate).ThenByDescending(m => m.MessageId)
				.Select(m => m.MessageText)
				.FirstOrDefaultAsync(ct) ?? throw new UserFacingException("這張工單還沒有回覆，沒有信可以寄");
			var failure = await MailReplyAsync(id, HtmlWhitelist.Sanitize(reply), userId);
			return failure == null ? "已經把最後一則回覆再寄一次" : throw new UserFacingException($"信沒有寄出去：{failure}");
		}

		public Task CloseAsync(int id, int userId, CancellationToken ct = default)
			=> SetStatusAsync(id, TicketCodes.StatusClosed, ActionClose, userId, ct);

		public Task ReopenAsync(int id, int userId, CancellationToken ct = default)
			=> SetStatusAsync(id, TicketCodes.StatusPending, ActionReopen, userId, ct);

		private Task<int> SetStatusAsync(int id, int status, string action, int userId, CancellationToken ct)
			=> _db.InTransactionAsync(async () =>
			{
				var ticket = await LockAsync(id, ct);
				// 結案只能從還沒結案的來，重新開啟只能從已結案的來；同時按兩次的只算一次
				if ((status == TicketCodes.StatusClosed) == (ticket.Status == TicketCodes.StatusClosed))
					throw new UserFacingException(status == TicketCodes.StatusClosed ? "這張工單已經結案了，請重新整理" : "這張工單沒有結案，不用重新開啟，請重新整理");
				ChangeStatus(ticket, status, action, userId, TaiwanTime.Now);
				return await _db.SaveChangesAsync(ct);
			}, ct);

		// 同一張工單一次只處理一個動作
		private async Task<CsTicket> LockAsync(int id, CancellationToken ct)
			=> await _db.CsTickets.FromSql($"SELECT * FROM CS_Ticket WITH (UPDLOCK) WHERE TicketId = {id}").FirstOrDefaultAsync(ct)
				?? throw new UserFacingException(NotFound);

		private void ChangeStatus(CsTicket ticket, int status, string action, int userId, DateTime now)
		{
			_db.CsTicketHistories.Add(new CsTicketHistory
			{
				TicketId = ticket.TicketId,
				Action = action,
				OldStatus = (byte)ticket.Status,
				NewStatus = (byte)status,
				ChangedBy = userId,
				ChangedDate = now
			});
			ticket.Status = status;
			ticket.RevisedDate = now;
		}

		/// <summary>寄出回覆並記在處理紀錄。寄成功回傳 null，否則回傳沒寄成的原因</summary>
		private async Task<string?> MailReplyAsync(int ticketId, string replyHtml, int userId)
		{
			var ticket = await _db.CsTickets.AsNoTracking()
				.Where(t => t.TicketId == ticketId)
				.Select(t => new { t.Subject, t.Email, AccountEmail = _db.AspNetUsers.Where(u => u.UserNumberId == t.UserId).Select(u => u.Email).FirstOrDefault() })
				.FirstAsync();
			var address = MailAddress(ticket.Email, ticket.AccountEmail);
			// 紀錄不寫出是哪個信箱，會員刪除帳戶時才不會留下個人資料
			var source = string.IsNullOrWhiteSpace(ticket.Email) ? "會員帳號的 Email" : "工單上的 Email";
			var failure = address == null ? "這張工單沒有留 Email，請改用其他方式聯絡客戶" : null;
			if (address != null)
			{
				try
				{
					await _email.SendEmailAsync(address, $"tHerd 客服中心 - 您的問題已有回覆 (#{ticketId})", MailBody(ticket.Subject, replyHtml));
				}
				catch (Exception ex)
				{
					_logger.LogError(ex, "工單 {TicketId} 回覆通知寄信失敗", ticketId);
					failure = "寄信伺服器沒有回應，請稍後按「重寄通知信」再寄一次";
				}
			}

			_db.CsTicketHistories.Add(new CsTicketHistory
			{
				TicketId = ticketId,
				Action = ActionMail,
				Note = failure == null ? $"寄到{source}" : address == null ? "沒有 Email，沒有寄出" : $"寄到{source}，沒有成功",
				ChangedBy = userId,
				ChangedDate = TaiwanTime.Now
			});
			await _db.SaveChangesAsync();
			return failure;
		}

		private static string MailBody(string subject, string replyHtml) => $$"""
			<style>table { border-collapse: collapse; } td, th { border: 1px solid #ced4da; padding: 4px 8px; }</style>
			<p>您好：</p>
			<p>您提交的問題「<b>{{WebUtility.HtmlEncode(subject)}}</b>」已有回覆：</p>
			<div style="background:#f8f9fa;padding:1rem;border-radius:8px;border:1px solid #ddd;">{{replyHtml}}</div>
			<p>如需進一步協助，請直接回覆此信件，我們將盡快為您服務。</p>
			<p style="color:#888;font-size:0.9em">tHerd 客服中心 敬上</p>
			""";

		#endregion
	}
}
