using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.CS;

namespace tHerdBackend.CS.Rcl.Areas.CS.Controllers
{
	[Area("CS")]
	[Authorize]
	public class CsTicketsController : Controller
	{
		private const string ReplySavedMailFailed = "回覆已儲存，但通知信寄送失敗，請稍後改用其他方式聯絡客戶。";

		private readonly ICsTicketService _service;
		private readonly ILogger<CsTicketsController> _logger;

		public CsTicketsController(ICsTicketService service, ILogger<CsTicketsController> logger)
		{
			_service = service;
			_logger = logger;
		}

		// 工單清單頁
		public async Task<IActionResult> Index([FromQuery] TicketQuery query)
		{
			var tickets = await _service.SearchAsync(query);
			ViewData["Query"] = query;
			ViewData["Categories"] = await _service.GetCategoryOptionsAsync();
			return View(tickets);
		}

		// 單筆詳情頁（含Email、UserId、留言）
		public async Task<IActionResult> Details(int id)
		{
			var ticket = await _service.GetTicketByIdAsync(id);
			if (ticket == null)
				return NotFound("找不到該工單");

			return View(ticket);
		}

		// 回覆信件（表單版）
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Reply(int ticketId, string replyText)
		{
			try
			{
				var mailed = await _service.AddReplyAsync(ticketId, replyText);
				if (mailed) TempData["Success"] = "回覆已寄出！";
				else TempData["Error"] = ReplySavedMailFailed;
			}
			catch (UserFacingException ex)
			{
				TempData["Error"] = ex.Message;
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "工單 {TicketId} 回覆失敗", ticketId);
				TempData["Error"] = "回覆失敗，請稍後再試。";
			}

			return RedirectToAction("Details", new { id = ticketId });
		}

		// 回覆信件（Ajax 版，前端 fetch 使用）
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ReplyAjax(int ticketId, string replyText)
		{
			try
			{
				var mailed = await _service.AddReplyAsync(ticketId, replyText);
				return Json(new
				{
					ok = true,
					mailed,
					message = mailed ? "回覆信件已寄出！" : ReplySavedMailFailed,
					redirectUrl = Url.Action("Index", "CsTickets", new { area = "CS" })
				});
			}
			catch (UserFacingException ex)
			{
				return Json(new { ok = false, message = ex.Message });
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "工單 {TicketId} 回覆失敗", ticketId);
				return Json(new { ok = false, message = "回覆失敗，請稍後再試。" });
			}
		}
	}
}
