using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.Models;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.CNT
{
	/// <summary>文章排程時間到了自動發布、下架；沒有執行時後台看得到原因</summary>
	[Collection(DatabaseCollection.Name)]
	public class ArticleScheduleTests(TestDatabase database)
	{
		private const string NoContent = "執行時文章沒有內容";

		private readonly TestData _data = new(database);

		[Theory]
		[InlineData(ArticleCodes.Draft, ScheduleCodes.Publish, ArticleCodes.Published)]
		[InlineData(ArticleCodes.Published, ScheduleCodes.Unpublish, ArticleCodes.Archived)]
		public async Task 時間到了照排程執行(string before, string action, string after)
		{
			var page = await ArticleAsync(p => p.Status = before);
			await AddScheduleAsync(page, action);

			await RunDueAsync();

			var row = await RowAsync(page);
			Assert.Equal((after, ScheduleCodes.Done, null), (row.PageStatus, row.Status, row.FailReason));
		}

		[Fact]
		public async Task 沒有內容不發布並寫出原因()
		{
			var page = await ArticleAsync(p => p.CntPageBlocks = []);
			await AddScheduleAsync(page);

			await RunDueAsync();

			var row = await RowAsync(page);
			Assert.Equal((ArticleCodes.Draft, ScheduleCodes.Failed, NoContent), (row.PageStatus, row.Status, row.FailReason));
			Assert.Equal(NoContent, (await FailedAsync(page)).FailReason);
		}

		[Fact]
		public async Task 在回收桶不執行並寫出原因()
		{
			var page = await ArticleAsync(p => p.Status = ArticleCodes.Trashed);
			await AddScheduleAsync(page);

			await RunDueAsync();

			var row = await RowAsync(page);
			Assert.Equal((ArticleCodes.Trashed, ScheduleCodes.Failed, "執行時文章在回收桶"), (row.PageStatus, row.Status, row.FailReason));
		}

		[Fact]
		public async Task 重新排時間就清掉原因()
		{
			var page = await ArticleAsync(p => p.CntPageBlocks = []);
			var id = await AddScheduleAsync(page);
			await RunDueAsync();

			await RescheduleAsync(id, TaiwanTime.Now.AddDays(1));

			var row = await RowAsync(page);
			Assert.Equal((ScheduleCodes.Pending, null), (row.Status, row.FailReason));
		}

		// 每 15 秒會再試一次，超過預定時間 10 分鐘才放棄
		[Theory]
		[InlineData(9, ScheduleCodes.Pending, null)]
		[InlineData(11, ScheduleCodes.Failed, "執行時系統出錯，過了預定時間 10 分鐘仍沒有成功")]
		public async Task 系統出錯先重試過了十分鐘才寫成失敗(int minutesLate, string status, string? reason)
		{
			var page = await ArticleAsync();
			await AddScheduleAsync(page, minutesLate: minutesLate);

			await SqlAsync($"ALTER TABLE CNT_Page WITH NOCHECK ADD CONSTRAINT CK_Test_Publish CHECK (PageId <> {page} OR Status <> '1')");
			try
			{
				await RunDueAsync();
			}
			finally
			{
				await SqlAsync("ALTER TABLE CNT_Page DROP CONSTRAINT CK_Test_Publish");
			}

			var row = await RowAsync(page);
			Assert.Equal((ArticleCodes.Draft, status, reason), (row.PageStatus, row.Status, row.FailReason));
		}

		private Task<int> ArticleAsync(Action<CntPage>? change = null) => _data.PaidArticleAsync(change: p =>
		{
			(p.IsPaidContent, p.Price, p.Status, p.PublishedDate) = (false, 0, ArticleCodes.Draft, null);
			change?.Invoke(p);
			if (p.Status != ArticleCodes.Draft) p.PublishedDate = p.CreatedDate;
		});

		/// <summary>後台不能排過去的時間，已經到時間的直接寫進資料庫</summary>
		private async Task<int> AddScheduleAsync(int page, string action = ScheduleCodes.Publish, int minutesLate = 0)
		{
			await using var scope = database.NewScope();
			var schedule = new CntSchedule
			{
				PageId = page,
				ActionType = action,
				ScheduledDate = TaiwanTime.Now.AddMinutes(-minutesLate).AddSeconds(-1),
				Status = ScheduleCodes.Pending
			};
			scope.Db.Add(schedule);
			await scope.Db.SaveChangesAsync();
			return schedule.ScheduleId;
		}

		private async Task RescheduleAsync(int id, DateTime at)
		{
			await using var scope = database.NewScope();
			var schedules = scope.Get<IArticleScheduleAdminService>();
			var form = (await schedules.GetFormAsync(id, null))!;
			form.ScheduledDate = at;
			Assert.Empty((await schedules.SaveAsync(form)).Errors);
		}

		private async Task RunDueAsync()
		{
			await using var scope = database.NewScope();
			await scope.Get<IArticleScheduleAdminService>().RunDueAsync();
		}

		/// <summary>文章編輯頁上的排程</summary>
		private async Task<ScheduleRowDto> RowAsync(int page)
		{
			await using var scope = database.NewScope();
			return Assert.Single(await scope.Get<IArticleScheduleAdminService>().GetByArticleAsync(page));
		}

		/// <summary>排程清單的「失敗」分頁</summary>
		private async Task<ScheduleRowDto> FailedAsync(int page)
		{
			await using var scope = database.NewScope();
			var filter = new ScheduleFilter { Tab = ScheduleCodes.Failed, Keyword = page.ToString() };
			return Assert.Single((await scope.Get<IArticleScheduleAdminService>().GetListAsync(filter, new ListQuery(0, 0, 10, null, null, false))).Rows, r => r.PageId == page);
		}

		private async Task SqlAsync(string sql)
		{
			await using var scope = database.NewScope();
			await scope.Db.Database.ExecuteSqlRawAsync(sql);
		}
	}
}
