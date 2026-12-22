using System.Globalization;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;

namespace tHerdBackend.Services.MKT
{
	/// <summary>活動、優惠券、廣告共用：依起訖與啟用分成四種狀態，清單分頁、筆數與月曆都用同一套條件</summary>
	internal static class MktSchedule
	{
		// 活動、廣告只填日期，結束日當天整天有效（和前台用的 MktLiveFilter 同一個界線）；優惠券填到時分
		private static DateTime EndCutoff<TRow>(DateTime now) => typeof(TRow) == typeof(CouponRowDto) ? now : now.Date;

		private static string StateOf(MktRowDto row, DateTime now, DateTime cutoff)
			=> !row.Enabled ? MktStates.Disabled
				: row.EndDate < cutoff ? MktStates.Ended
				: row.StartDate > now ? MktStates.Upcoming
				: MktStates.Active;

		private static IQueryable<TRow> InState<TRow>(IQueryable<TRow> rows, string? state, DateTime now, DateTime cutoff) where TRow : MktRowDto
			=> state switch
			{
				MktStates.Active => rows.Where(r => r.Enabled && r.StartDate <= now && (r.EndDate == null || r.EndDate >= cutoff)),
				MktStates.Upcoming => rows.Where(r => r.Enabled && r.StartDate > now && (r.EndDate == null || r.EndDate >= cutoff)),
				MktStates.Ended => rows.Where(r => r.Enabled && r.EndDate < cutoff),
				MktStates.Disabled => rows.Where(r => !r.Enabled),
				_ => rows
			};

		/// <summary>清單的一頁。sort 處理各清單自己的排序欄位，回傳 null 時照開始日期排</summary>
		public static async Task<(int Total, int Filtered, List<TRow> Rows, Dictionary<string, int> Counts)> ToPageAsync<TRow>(
			this IQueryable<TRow> rows, int total, string? tab, ListQuery list,
			Func<IQueryable<TRow>, IOrderedQueryable<TRow>?> sort, CancellationToken ct) where TRow : MktRowDto
		{
			var now = TaiwanTime.Now;
			var cutoff = EndCutoff<TRow>(now);

			// 一次查完各狀態的筆數；進行中就是剩下的
			var sum = await rows.GroupBy(_ => 1)
				.Select(g => new
				{
					All = g.Count(),
					Disabled = g.Count(r => !r.Enabled),
					Ended = g.Count(r => r.Enabled && r.EndDate < cutoff),
					Upcoming = g.Count(r => r.Enabled && r.StartDate > now && (r.EndDate == null || r.EndDate >= cutoff))
				})
				.FirstOrDefaultAsync(ct);
			var counts = new Dictionary<string, int>
			{
				[MktStates.All] = sum?.All ?? 0,
				[MktStates.Disabled] = sum?.Disabled ?? 0,
				[MktStates.Ended] = sum?.Ended ?? 0,
				[MktStates.Upcoming] = sum?.Upcoming ?? 0,
				[MktStates.Active] = sum == null ? 0 : sum.All - sum.Disabled - sum.Ended - sum.Upcoming
			};

			var query = InState(rows, tab, now, cutoff);
			var ordered = sort(query) ?? (list.SortBy == "name" ? query.Sort(r => r.Name, list.Descending) : query.Sort(r => r.StartDate, list.SortBy != "startDate" || list.Descending));
			var page = await ordered.ThenByDescending(r => r.Id).Skip(list.Start).Take(list.Length).ToListAsync(ct);
			foreach (var row in page) row.State = StateOf(row, now, cutoff);

			return (total, tab != null && counts.TryGetValue(tab, out var filtered) ? filtered : counts[MktStates.All], page, counts);
		}

		public static async Task<List<MktEventDto>> ToEventsAsync<TRow>(this IQueryable<TRow> rows, DateTime from, DateTime to, CancellationToken ct) where TRow : MktRowDto
		{
			var now = TaiwanTime.Now;
			var cutoff = EndCutoff<TRow>(now);
			static string Day(DateTime value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

			var found = await rows
				.Where(r => r.StartDate < to && (r.EndDate == null || r.EndDate >= from))
				.OrderBy(r => r.StartDate).ThenBy(r => r.Id)
				.ToListAsync(ct);
			return found.ConvertAll(r => new MktEventDto(r.Id, r.Name, Day(r.StartDate), Day(r.EndDate?.AddDays(1) ?? to), StateOf(r, now, cutoff)));
		}
	}
}
