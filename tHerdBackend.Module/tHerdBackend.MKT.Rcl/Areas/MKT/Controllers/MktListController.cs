using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.MKT.Rcl.Areas.MKT.Controllers
{
	/// <summary>活動、優惠券、廣告三頁共用：清單與月曆的資料</summary>
	[Area("MKT")]
	public abstract class MktListController<TRow> : Controller where TRow : MktRowDto
	{
		/// <summary>月曆一次最多查一年多一點</summary>
		private const int MaxEventDays = 400;

		private readonly IMktListService<TRow> _lists;

		protected MktListController(IMktListService<TRow> lists) => _lists = lists;

		[HttpGet]
		public IActionResult Index() => View();

		[HttpGet]
		public async Task<IActionResult> List([FromQuery] DataTableRequest? request, [FromQuery] MktFilter filter, CancellationToken ct)
		{
			var list = ListQuery.From(request);
			var (total, filtered, rows, counts) = await _lists.GetListAsync(filter, list, ct);
			return this.ListPage(list, total, filtered, rows, counts);
		}

		/// <summary>月曆畫面範圍內的資料，start、end 由 FullCalendar 帶入</summary>
		[HttpGet]
		public async Task<IActionResult> Events(DateTimeOffset start, DateTimeOffset end, CancellationToken ct)
		{
			var from = start.Date;
			var to = end.Date;
			if (!ModelState.IsValid || to <= from || (to - from).TotalDays > MaxEventDays) throw new UserFacingException("月曆的日期範圍不正確，請重新整理");
			return Json(await _lists.GetEventsAsync(from, to, ct));
		}
	}
}
