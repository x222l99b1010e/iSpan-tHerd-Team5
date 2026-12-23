using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.CNT
{
	/// <summary>文章、內容區塊、排程三個服務共用的讀取與狀態規則</summary>
	internal static class ArticleStore
	{
		public const string NotFound = "找不到這篇文章，可能已經被移到回收桶，請重新整理";

		public static IQueryable<CntPage> Articles(this tHerdDBContext db) => db.CntPages.Where(p => !p.IsDeleted);

		/// <summary>
		/// 讀出文章並鎖住到交易結束：區塊、排程、狀態互相影響，同一篇文章一次只讓一個人改。
		/// 要在 InTransactionAsync 裡呼叫；找不到或在回收桶會丟 <see cref="UserFacingException"/>
		/// </summary>
		public static async Task<CntPage> LockArticleAsync(this tHerdDBContext db, int pageId, CancellationToken ct, bool includeTrashed = false)
		{
			var page = await db.CntPages.FromSql($"SELECT * FROM CNT_Page WITH (UPDLOCK) WHERE PageId = {pageId} AND IsDeleted = 0").FirstOrDefaultAsync(ct);
			if (page == null || (page.Status == ArticleCodes.Trashed && !includeTrashed)) throw new UserFacingException(NotFound);
			return page;
		}

		/// <summary>至少有一個區塊有內容，才能發布</summary>
		public static Task<bool> HasContentAsync(this tHerdDBContext db, int pageId, CancellationToken ct)
			=> db.CntPageBlocks.AnyAsync(b => b.PageId == pageId && b.Content != null && b.Content != "", ct);

		/// <summary>換狀態。第一次發布時記下發布時間，改回草稿會清掉（資料庫規定發布時間不能早於建立時間）</summary>
		public static void SetStatus(this CntPage page, string status, DateTime now)
		{
			page.Status = status;
			page.RevisedDate = now;
			if (status == ArticleCodes.Published) page.PublishedDate ??= now < page.CreatedDate ? page.CreatedDate : now;
			else if (status == ArticleCodes.Draft) page.PublishedDate = null;
		}

		/// <summary>還沒執行的排程照時間先後推演一遍，回傳第一個接不起來的地方；沒問題回傳 null</summary>
		public static string? CheckSchedules(string status, IEnumerable<(DateTime At, string Action)> pending)
		{
			foreach (var (at, action) in pending.OrderBy(p => p.At))
			{
				if (action == ScheduleCodes.Publish && status == ArticleCodes.Published)
					return $"{at:yyyy/MM/dd HH:mm} 要發布時，文章已經是發布狀態";
				if (action == ScheduleCodes.Unpublish && status != ArticleCodes.Published)
					return $"{at:yyyy/MM/dd HH:mm} 要下架時，文章不是發布狀態";
				status = action == ScheduleCodes.Publish ? ArticleCodes.Published : ArticleCodes.Archived;
			}
			return null;
		}

		public static async Task<List<(DateTime At, string Action)>> PendingSchedulesAsync(this tHerdDBContext db, int pageId, int exceptId, CancellationToken ct)
			=> (await db.CntSchedules.AsNoTracking()
				.Where(s => s.PageId == pageId && s.ScheduleId != exceptId && s.Status == ScheduleCodes.Pending)
				.Select(s => new { s.ScheduledDate, s.ActionType })
				.ToListAsync(ct))
				.Select(s => (s.ScheduledDate, s.ActionType)).ToList();

		/// <summary>改了狀態或刪了排程之後，剩下的排程接不起來時要提醒的話</summary>
		public static async Task<string> ScheduleWarningAsync(this tHerdDBContext db, CntPage page, CancellationToken ct)
			=> CheckSchedules(page.Status, await db.PendingSchedulesAsync(page.PageId, 0, ct)) is { } problem
				? $"\n請檢查剩下的排程：{problem}，到時候不會有作用"
				: "";

		public static void Touch(this CntPage page) => page.RevisedDate = TaiwanTime.Now;
	}
}
