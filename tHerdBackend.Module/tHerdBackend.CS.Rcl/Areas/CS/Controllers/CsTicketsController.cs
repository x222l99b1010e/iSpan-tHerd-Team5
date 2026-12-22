using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Interfaces.CS;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.CS.Rcl.Areas.CS.Controllers
{
	/// <summary>客服工單的查詢、回覆與結案</summary>
	[Area("CS")]
	public class CsTicketsController : Controller
	{
		private readonly ICsTicketAdminService _tickets;
		private readonly ICurrentUser _me;

		public CsTicketsController(ICsTicketAdminService tickets, ICurrentUser me)
		{
			_tickets = tickets;
			_me = me;
		}

		[HttpGet]
		public async Task<IActionResult> Index(CancellationToken ct) => View(await _tickets.GetCategoriesAsync(ct));

		[HttpGet]
		public async Task<IActionResult> List([FromQuery] DataTableRequest? request, [FromQuery] TicketFilter filter, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows, counts) = await _tickets.GetListAsync(filter, list, ct);
			return this.ListPage(list, total, filtered, rows, counts);
		}

		[HttpGet]
		public async Task<IActionResult> Details(int id, CancellationToken ct)
			=> await _tickets.GetDetailsAsync(id, ct) is { } details ? PartialView("_Details", details) : NotFound();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Reply(TicketReplyDto form, CancellationToken ct)
			=> ModelState.IsValid ? this.Saved(await _tickets.ReplyAsync(form, _me.UserNumberId, ct)) : this.InvalidForm();

		/// <summary>把最後一則回覆再寄一次</summary>
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Resend(int ticketId, CancellationToken ct)
			=> this.Saved(await _tickets.ResendAsync(ticketId, _me.UserNumberId, ct));

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Close(int ticketId, CancellationToken ct)
		{
			await _tickets.CloseAsync(ticketId, _me.UserNumberId, ct);
			return this.Saved("工單已結案");
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Reopen(int ticketId, CancellationToken ct)
		{
			await _tickets.ReopenAsync(ticketId, _me.UserNumberId, ct);
			return this.Saved("工單已重新開啟，回到待處理");
		}
	}
}
