using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.CNT
{
	public class ArticleScheduleAdminService : IArticleScheduleAdminService
	{
		private const int MaxYearsAhead = 5;
		private const int MaxArticleOptions = 500;
		private const int RunBatchSize = 20;

		/// <summary>執行時系統出錯（例如資料庫斷線）會一直重試，超過這麼久才標成失敗</summary>
		private static readonly TimeSpan RetryWindow = TimeSpan.FromMinutes(10);

		private const string ScheduleNotFound = "找不到這筆排程，可能已經被刪除，請重新整理";

		private readonly tHerdDBContext _db;
		private readonly ILogger<ArticleScheduleAdminService> _logger;

		public ArticleScheduleAdminService(tHerdDBContext db, ILogger<ArticleScheduleAdminService> logger)
		{
			_db = db;
			_logger = logger;
		}

		#region 查詢

		public async Task<(int Total, int Filtered, List<ScheduleRowDto> Rows, Dictionary<string, int> Counts)> GetListAsync(ScheduleFilter filter, ListQuery list, CancellationToken ct = default)
		{
			var schedules = _db.CntSchedules.AsNoTracking();
			var total = await schedules.CountAsync(ct);
			var keyword = filter.Keyword?.Trim();
			if (!string.IsNullOrEmpty(keyword))
			{
				var id = int.TryParse(keyword, out var number) ? number : 0;
				schedules = schedules.Where(s => s.Page.Title.Contains(keyword) || s.PageId == id);
			}
			if (!string.IsNullOrEmpty(filter.ActionType)) schedules = schedules.Where(s => s.ActionType == filter.ActionType);
			if (filter.From is { } from) schedules = schedules.Where(s => s.ScheduledDate >= from.Date);
			if (filter.To?.DayAfter() is { } before) schedules = schedules.Where(s => s.ScheduledDate < before);

			// 執行中只有幾秒鐘，和待執行算在一起
			var byStatus = await schedules.GroupBy(s => s.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
			var counts = ScheduleFilter.Tabs.ToDictionary(t => t.Value, _ => 0);
			foreach (var group in byStatus)
			{
				counts[group.Key switch
				{
					ScheduleCodes.Pending or ScheduleCodes.Running => ScheduleCodes.Pending,
					ScheduleCodes.Done => ScheduleCodes.Done,
					_ => ScheduleCodes.Failed
				}] += group.Count;
				counts[ScheduleFilter.All] += group.Count;
			}

			var current = counts.ContainsKey(filter.Tab ?? "") ? filter.Tab! : ScheduleCodes.Pending;
			schedules = current switch
			{
				ScheduleCodes.Pending => schedules.Where(s => s.Status == ScheduleCodes.Pending || s.Status == ScheduleCodes.Running),
				ScheduleCodes.Done => schedules.Where(s => s.Status == ScheduleCodes.Done),
				ScheduleCodes.Failed => schedules.Where(s => s.Status != ScheduleCodes.Pending && s.Status != ScheduleCodes.Running && s.Status != ScheduleCodes.Done),
				_ => schedules
			};

			var sorted = list.SortBy switch
			{
				"title" => schedules.Sort(s => s.Page.Title, list.Descending),
				"actionType" => schedules.Sort(s => s.ActionType, list.Descending),
				"status" => schedules.Sort(s => s.Status, list.Descending),
				_ => schedules.Sort(s => s.ScheduledDate, list.Descending)
			};
			var rows = await ToRows(sorted.ThenBy(s => s.ScheduleId).Skip(list.Start).Take(list.Length)).ToListAsync(ct);
			return (total, counts[current], rows, counts);
		}

		public Task<List<ScheduleRowDto>> GetByArticleAsync(int pageId, CancellationToken ct = default)
			=> ToRows(_db.CntSchedules.AsNoTracking().Where(s => s.PageId == pageId).OrderBy(s => s.ScheduledDate).ThenBy(s => s.ScheduleId)).ToListAsync(ct);

		private static IQueryable<ScheduleRowDto> ToRows(IQueryable<CntSchedule> schedules) => schedules.Select(s => new ScheduleRowDto
		{
			ScheduleId = s.ScheduleId,
			PageId = s.PageId,
			Title = s.Page.Title,
			PageStatus = s.Page.Status,
			ActionType = s.ActionType,
			ScheduledDate = s.ScheduledDate,
			Status = s.Status,
			FailReason = s.FailReason
		});

		public async Task<ScheduleFormDto?> GetFormAsync(int? id, int? pageId, CancellationToken ct = default)
		{
			if (id != null)
			{
				return await _db.CntSchedules.AsNoTracking().Include(s => s.Page).FirstOrDefaultAsync(s => s.ScheduleId == id, ct) is not { } schedule ? null
					: new ScheduleFormDto
					{
						ScheduleId = schedule.ScheduleId,
						Version = VersionOf(schedule),
						PageId = schedule.PageId,
						Title = schedule.Page.Title,
						ActionType = schedule.ActionType,
						ScheduledDate = schedule.ScheduledDate
					};
			}

			var articles = _db.Articles().AsNoTracking().Where(p => p.Status != ArticleCodes.Trashed);
			if (pageId != null)
			{
				var page = await articles.FirstOrDefaultAsync(p => p.PageId == pageId, ct);
				return page == null ? null : new ScheduleFormDto
				{
					PageId = page.PageId,
					Title = page.Title,
					ActionType = page.Status == ArticleCodes.Published ? ScheduleCodes.Unpublish : ScheduleCodes.Publish
				};
			}
			return new ScheduleFormDto
			{
				Articles = await articles.OrderByDescending(p => p.PageId).Take(MaxArticleOptions)
					.Select(p => new ScheduleArticleDto(p.PageId, p.Title, p.Status)).ToListAsync(ct)
			};
		}

		private static string VersionOf(CntSchedule schedule) => ContentVersion.Of(schedule.ActionType, schedule.ScheduledDate, schedule.Status);

		#endregion

		#region 存檔

		public Task<(string Message, List<FieldError> Errors)> SaveAsync(ScheduleEditDto form, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				CntSchedule? schedule = null;
				if (form.ScheduleId != 0)
				{
					form.PageId = await _db.CntSchedules.Where(s => s.ScheduleId == form.ScheduleId).Select(s => (int?)s.PageId).FirstOrDefaultAsync(ct)
						?? throw new UserFacingException(ScheduleNotFound);
				}
				var page = await _db.LockArticleAsync(form.PageId!.Value, ct);
				if (form.ScheduleId != 0)
				{
					// 鎖住這一筆，存檔時背景服務不能剛好開始執行
					schedule = await _db.CntSchedules.FromSql($"SELECT * FROM CNT_Schedule WITH (UPDLOCK) WHERE ScheduleId = {form.ScheduleId}").FirstOrDefaultAsync(ct)
						?? throw new UserFacingException(ScheduleNotFound);
					if (schedule.Status is not (ScheduleCodes.Pending or ScheduleCodes.Failed))
						throw new UserFacingException("這筆排程已經執行，不能再改。需要的話請另外新增一筆");
					if (VersionOf(schedule) != form.Version) throw new UserFacingException(UserFacingException.ChangedByOthers);
				}

				var errors = new List<FieldError>();
				var at = form.ScheduledDate!.Value;
				var pending = await _db.PendingSchedulesAsync(page.PageId, form.ScheduleId, ct);
				if (ScheduleCodes.Actions.All(a => a.Value != form.ActionType)) errors.Add(new FieldError(nameof(form.ActionType), "請選擇動作"));
				if (at <= TaiwanTime.Now) errors.Add(new FieldError(nameof(form.ScheduledDate), "時間要晚於現在"));
				else if (at > TaiwanTime.Now.AddYears(MaxYearsAhead)) errors.Add(new FieldError(nameof(form.ScheduledDate), $"時間最遠到 {MaxYearsAhead} 年後"));
				else if (pending.Any(p => p.At == at)) errors.Add(new FieldError(nameof(form.ScheduledDate), "這篇文章在同一時間已經有別的排程"));
				if (errors.Count == 0 && ArticleStore.CheckSchedules(page.Status, pending.Append((at, form.ActionType!))) is { } problem)
					errors.Add(new FieldError(nameof(form.ScheduledDate), $"順序不對：{problem}"));
				if (errors.Count > 0) return ("", errors);

				if (schedule == null)
				{
					schedule = new CntSchedule { PageId = page.PageId };
					_db.CntSchedules.Add(schedule);
				}
				schedule.ActionType = form.ActionType;
				schedule.ScheduledDate = at;
				schedule.Status = ScheduleCodes.Pending;
				schedule.FailReason = null;
				await _db.SaveChangesAsync(ct);

				var message = $"{at:yyyy/MM/dd HH:mm} 會自動{ScheduleCodes.ActionText(form.ActionType)}這篇文章";
				if (form.ActionType == ScheduleCodes.Publish && !await _db.HasContentAsync(page.PageId, ct))
					message += "\n文章還沒有內容，到時候如果還是沒有，就不會發布";
				return (message, errors);
			}, ct);

		public Task<string> DeleteAsync(int id, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				var pageId = await _db.CntSchedules.Where(s => s.ScheduleId == id).Select(s => (int?)s.PageId).FirstOrDefaultAsync(ct)
					?? throw new UserFacingException(ScheduleNotFound);
				var page = await _db.LockArticleAsync(pageId, ct, includeTrashed: true);
				if (await _db.CntSchedules.Where(s => s.ScheduleId == id && s.Status != ScheduleCodes.Running).ExecuteDeleteAsync(ct) == 0)
					throw new UserFacingException("這筆排程正在執行，請稍後再試");
				return "排程已刪除" + (page.Status == ArticleCodes.Trashed ? "" : await _db.ScheduleWarningAsync(page, ct));
			}, ct);

		#endregion

		#region 執行

		public Task<int> ResetInterruptedAsync(CancellationToken ct = default)
			=> _db.CntSchedules.Where(s => s.Status == ScheduleCodes.Running)
				.ExecuteUpdateAsync(set => set.SetProperty(s => s.Status, ScheduleCodes.Pending), ct);

		public async Task RunDueAsync(CancellationToken ct = default)
		{
			var now = TaiwanTime.Now;
			var due = await _db.CntSchedules.AsNoTracking()
				.Where(s => s.Status == ScheduleCodes.Pending && s.ScheduledDate <= now)
				.OrderBy(s => s.ScheduledDate).ThenBy(s => s.ScheduleId)
				.Select(s => new { s.ScheduleId, s.ScheduledDate })
				.Take(RunBatchSize)
				.ToListAsync(ct);

			foreach (var item in due)
			{
				if (await StartAsync(item.ScheduleId, now, ct) == 0) continue;
				_db.ChangeTracker.Clear();
				try
				{
					await RunAsync(item.ScheduleId, ct);
				}
				catch (Exception ex) when (ex is not OperationCanceledException)
				{
					_logger.LogError(ex, "文章排程 {ScheduleId} 執行失敗", item.ScheduleId);
					var reason = now - item.ScheduledDate > RetryWindow ? $"執行時系統出錯，過了預定時間 {RetryWindow.TotalMinutes:0} 分鐘仍沒有成功" : null;
					await _db.CntSchedules.Where(s => s.ScheduleId == item.ScheduleId && s.Status == ScheduleCodes.Running)
						.ExecuteUpdateAsync(set => set
							.SetProperty(s => s.Status, reason == null ? ScheduleCodes.Pending : ScheduleCodes.Failed)
							.SetProperty(s => s.FailReason, reason), CancellationToken.None);
				}
			}
		}

		/// <summary>
		/// 待執行換成執行中只有一個人會成功，兩台主機不會同時處理同一筆。
		/// 處理前面幾筆的時候可能有人改了時間，所以再確認一次時間到了沒
		/// </summary>
		private Task<int> StartAsync(int id, DateTime now, CancellationToken ct)
			=> _db.CntSchedules.Where(s => s.ScheduleId == id && s.Status == ScheduleCodes.Pending && s.ScheduledDate <= now)
				.ExecuteUpdateAsync(set => set.SetProperty(s => s.Status, ScheduleCodes.Running), ct);

		private Task<bool> RunAsync(int id, CancellationToken ct)
			=> _db.InTransactionAsync(async () =>
			{
				var schedule = await _db.CntSchedules.FirstAsync(s => s.ScheduleId == id, ct);
				var page = await _db.CntPages.FromSql($"SELECT * FROM CNT_Page WITH (UPDLOCK) WHERE PageId = {schedule.PageId}").FirstAsync(ct);
				var problem = await ApplyAsync(page, schedule.ActionType, ct);
				schedule.Status = problem == null ? ScheduleCodes.Done : ScheduleCodes.Failed;
				schedule.FailReason = problem;
				await _db.SaveChangesAsync(ct);
				if (problem == null) _logger.LogInformation("文章 {PageId} 已照排程{Action}", page.PageId, ScheduleCodes.ActionText(schedule.ActionType));
				else _logger.LogWarning("文章 {PageId} 的排程 {ScheduleId} 沒有執行：{Problem}", page.PageId, id, problem);
				return true;
			}, ct);

		/// <summary>換文章狀態；不能執行時回傳原因。已經是目標狀態就不用做事</summary>
		private async Task<string?> ApplyAsync(CntPage page, string action, CancellationToken ct)
		{
			if (page.IsDeleted || page.Status == ArticleCodes.Trashed) return "執行時文章在回收桶";
			switch (action)
			{
				case ScheduleCodes.Publish:
					if (page.Status == ArticleCodes.Published) return null;
					if (!await _db.HasContentAsync(page.PageId, ct)) return "執行時文章沒有內容";
					page.SetStatus(ArticleCodes.Published, TaiwanTime.Now);
					return null;
				case ScheduleCodes.Unpublish:
					if (page.Status == ArticleCodes.Published) page.SetStatus(ArticleCodes.Archived, TaiwanTime.Now);
					return null;
				default:
					return "不支援的動作，請改選發布或下架";
			}
		}

		#endregion
	}
}
