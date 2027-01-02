using System.Net;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.CS
{
	/// <summary>系統發現多收了款項、需要人員退款時開的客服工單</summary>
	public static class RefundTickets
	{
		/// <summary>系統開單在處理紀錄裡的動作名稱</summary>
		public const string ActionOpen = "建立";

		/// <summary>
		/// 系統後來自己把款項退成功了：在那張退款工單留一則訊息告訴客戶。客戶沒有另外留言的話改成已回覆，不自動結案。
		/// 要在交易裡呼叫，由呼叫的人存檔。沒有那張工單時回傳 false
		/// </summary>
		public static async Task<bool> ReportRefundedAsync(this tHerdDBContext db, int userNumberId, string subject, CancellationToken ct)
		{
			var ticket = await db.CsTickets
				.FromSql($"SELECT * FROM CS_Ticket WITH (UPDLOCK) WHERE UserId = {userNumberId} AND Subject = {subject}")
				.FirstOrDefaultAsync(ct);
			if (ticket == null) return false;

			var now = TaiwanTime.Now;
			var isWaiting = ticket.Status == TicketCodes.StatusPending
				&& !await db.CsTicketMessages.AnyAsync(m => m.TicketId == ticket.TicketId && m.SenderType == TicketCodes.SenderCustomer, ct);
			var status = isWaiting ? TicketCodes.StatusReplied : ticket.Status;
			db.CsTicketHistories.Add(new CsTicketHistory
			{
				TicketId = ticket.TicketId,
				Action = "回覆",
				OldStatus = (byte)ticket.Status,
				NewStatus = (byte)status,
				Note = "系統自動退款成功",
				ChangedBy = AuditInfoDto.SystemUserId,
				ChangedDate = now
			});
			db.CsTicketMessages.Add(new CsTicketMessage
			{
				TicketId = ticket.TicketId,
				SenderType = TicketCodes.SenderStaff,
				MessageText = WebUtility.HtmlEncode("多收的款項已經退回，不需要再做任何事。"),
				CreatedDate = now
			});
			ticket.Status = status;
			ticket.RevisedDate = now;
			return true;
		}

		/// <summary>加一張工單，由呼叫的人存檔</summary>
		/// <param name="note">給客服看的處理紀錄</param>
		/// <param name="reason">給會員看的說明，後面會接「會為您辦理退款」</param>
		public static async Task AddRefundTicketAsync(this tHerdDBContext db, int userNumberId, string subject, string note, string reason, CancellationToken ct)
		{
			var now = TaiwanTime.Now;
			var email = await db.AspNetUsers.Where(u => u.UserNumberId == userNumberId).Select(u => u.Email).FirstOrDefaultAsync(ct);
			db.CsTickets.Add(new CsTicket
			{
				UserId = userNumberId,
				Email = email != null && UserProfileRules.IsDeletedEmail(email) ? null : email,
				CategoryId = await db.CsFaqCategories.Where(c => c.IsActive && c.CategoryName.Contains("退款"))
					.OrderBy(c => c.CategoryId).Select(c => (int?)c.CategoryId).FirstOrDefaultAsync(ct),
				Subject = subject,
				Status = TicketCodes.StatusPending,
				Priority = TicketCodes.PriorityHigh,
				CreatedDate = now,
				CsTicketHistories = [new() { Action = ActionOpen, NewStatus = (byte)TicketCodes.StatusPending, Note = note, ChangedBy = AuditInfoDto.SystemUserId, ChangedDate = now }],
				// 客服訊息在前台是當 HTML 顯示的
				CsTicketMessages = [new() { SenderType = TicketCodes.SenderStaff, MessageText = WebUtility.HtmlEncode(reason + "我們會為您辦理退款，不需要再操作，完成後會在這裡通知您。"), CreatedDate = now }]
			});
		}
	}
}
