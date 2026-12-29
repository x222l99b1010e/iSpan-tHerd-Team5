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
		/// <summary>加一張工單，由呼叫的人存檔</summary>
		/// <param name="note">給客服看的處理紀錄</param>
		/// <param name="reason">給會員看的說明，後面會接「會為您辦理退款」</param>
		public static async Task AddRefundTicketAsync(this tHerdDBContext db, int userNumberId, string subject, string note, string reason, CancellationToken ct)
		{
			var now = TaiwanTime.Now;
			db.CsTickets.Add(new CsTicket
			{
				UserId = userNumberId,
				Email = await db.AspNetUsers.Where(u => u.UserNumberId == userNumberId).Select(u => u.Email).FirstOrDefaultAsync(ct),
				CategoryId = await db.CsFaqCategories.Where(c => c.IsActive && c.CategoryName.Contains("退款"))
					.OrderBy(c => c.CategoryId).Select(c => (int?)c.CategoryId).FirstOrDefaultAsync(ct),
				Subject = subject,
				Status = TicketCodes.StatusPending,
				Priority = TicketCodes.PriorityHigh,
				CreatedDate = now,
				CsTicketHistories = [new() { Action = "建立", NewStatus = (byte)TicketCodes.StatusPending, Note = note, ChangedBy = AuditInfoDto.SystemUserId, ChangedDate = now }],
				// 客服訊息在前台是當 HTML 顯示的
				CsTicketMessages = [new() { SenderType = TicketCodes.SenderStaff, MessageText = WebUtility.HtmlEncode(reason + "我們會為您辦理退款，不需要再操作，完成後會在這裡通知您。"), CreatedDate = now }]
			});
		}
	}
}
