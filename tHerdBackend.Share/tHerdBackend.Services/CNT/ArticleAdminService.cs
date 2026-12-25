using Microsoft.EntityFrameworkCore;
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
	public class ArticleAdminService : IArticleAdminService
	{
		private readonly tHerdDBContext _db;
		private readonly IArticleBlockAdminService _blocks;

		public ArticleAdminService(tHerdDBContext db, IArticleBlockAdminService blocks)
		{
			_db = db;
			_blocks = blocks;
		}

		#region 查詢

		public Task<List<ArticleTypeDto>> GetTypesAsync(CancellationToken ct = default)
			=> _db.CntPageTypes.AsNoTracking().OrderBy(t => t.PageTypeId).Select(t => new ArticleTypeDto(t.PageTypeId, t.TypeName)).ToListAsync(ct);

		public Task<List<ArticleTagOptionDto>> GetTagsAsync(CancellationToken ct = default)
			=> _db.CntTags.AsNoTracking().OrderBy(t => t.TagName).Select(t => new ArticleTagOptionDto(t.TagId, t.TagName, t.IsActive)).ToListAsync(ct);

		public async Task<(int Total, int Filtered, List<ArticleRowDto> Rows, Dictionary<string, int> Counts)> GetListAsync(ArticleFilter filter, ListQuery list, CancellationToken ct = default)
		{
			var pages = _db.Articles().AsNoTracking();
			var keyword = filter.Keyword?.Trim();
			if (!string.IsNullOrEmpty(keyword))
			{
				var id = int.TryParse(keyword, out var number) ? number : 0;
				pages = pages.Where(p => p.Title.Contains(keyword) || p.PageId == id);
			}
			if (filter.PageTypeId is { } typeId) pages = pages.Where(p => p.PageTypeId == typeId);
			if (filter.TagId is { } tagId) pages = pages.Where(p => p.CntPageTags.Any(t => t.TagId == tagId));

			var counts = await pages.GroupBy(p => p.Status).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
			counts[ArticleFilter.All] = counts.Where(c => c.Key != ArticleCodes.Trashed).Sum(c => c.Value);
			foreach (var (tab, _) in ArticleFilter.Tabs) counts.TryAdd(tab, 0);

			var current = ArticleFilter.Tabs.Any(t => t.Value == filter.Tab) ? filter.Tab! : ArticleFilter.All;
			pages = current == ArticleFilter.All ? pages.Where(p => p.Status != ArticleCodes.Trashed) : pages.Where(p => p.Status == current);

			var sorted = list.SortBy switch
			{
				"pageId" => pages.Sort(p => p.PageId, list.Descending),
				"title" => pages.Sort(p => p.Title, list.Descending),
				"typeName" => pages.Sort(p => p.PageType.TypeName, list.Descending),
				"status" => pages.Sort(p => p.Status, list.Descending),
				_ => pages.Sort(p => p.RevisedDate ?? p.CreatedDate, list.SortBy == null || list.Descending)
			};
			var rows = await sorted.ThenByDescending(p => p.PageId)
				.Skip(list.Start).Take(list.Length)
				.Select(p => new
				{
					Row = new ArticleRowDto
					{
						PageId = p.PageId,
						Title = p.Title,
						TypeName = p.PageType.TypeName,
						Status = p.Status,
						HasContent = p.CntPageBlocks.Any(b => b.Content != null && b.Content != ""),
						Price = p.IsPaidContent ? p.Price ?? 0 : null,
						Buyers = p.CntPurchases.Count(b => b.IsPaid),
						// 正在篩選的標籤排第一個，清單收起其他標籤時還看得到
						Tags = p.CntPageTags.OrderByDescending(t => t.TagId == filter.TagId).ThenBy(t => t.Tag.TagName).Select(t => t.Tag.TagName).ToList(),
						ChangedDate = p.RevisedDate ?? p.CreatedDate
					},
					Next = p.CntSchedules.Where(s => s.Status == ScheduleCodes.Pending)
						.OrderBy(s => s.ScheduledDate).ThenBy(s => s.ScheduleId)
						.Select(s => new { s.ScheduledDate, s.ActionType })
						.FirstOrDefault()
				})
				.ToListAsync(ct);
			foreach (var row in rows.Where(r => r.Next != null))
			{
				row.Row.NextDate = row.Next!.ScheduledDate;
				row.Row.NextAction = ScheduleCodes.ActionText(row.Next.ActionType);
			}
			return (await _db.Articles().CountAsync(p => p.Status != ArticleCodes.Trashed, ct), counts[current], rows.Select(r => r.Row).ToList(), counts);
		}

		public async Task<ArticleFormDto?> GetFormAsync(int? id, CancellationToken ct = default)
		{
			var form = new ArticleFormDto();
			if (id != null)
			{
				var page = await _db.Articles().AsNoTracking().Include(p => p.CntPageTags).FirstOrDefaultAsync(p => p.PageId == id && p.Status != ArticleCodes.Trashed, ct);
				if (page == null) return null;
				form = new ArticleFormDto
				{
					PageId = page.PageId,
					Version = VersionOf(page, page.CntPageTags.Select(t => t.TagId)),
					Title = page.Title,
					PageTypeId = page.PageTypeId,
					Status = page.Status,
					TagIds = page.CntPageTags.Select(t => t.TagId).ToList(),
					IsPaid = page.IsPaidContent,
					Price = page.Price is > 0 ? (int)page.Price : null,
					PreviewLength = page.PreviewLength,
					Buyers = await BuyerCountAsync(id.Value, ct),
					PublishedDate = page.PublishedDate,
					CreatedDate = page.CreatedDate,
					RevisedDate = page.RevisedDate
				};
			}
			form.Types = await GetTypesAsync(ct);
			form.Tags = (await GetTagsAsync(ct)).Where(t => t.IsActive || form.TagIds.Contains(t.TagId)).ToList();
			return form;
		}

		public async Task<ArticlePreviewDto?> GetPreviewAsync(int id, CancellationToken ct = default)
		{
			var preview = await _db.Articles().AsNoTracking().Where(p => p.PageId == id)
				.Select(p => new ArticlePreviewDto
				{
					Title = p.Title,
					TypeName = p.PageType.TypeName,
					Status = p.Status,
					Tags = p.CntPageTags.OrderBy(t => t.Tag.TagName).Select(t => t.Tag.TagName).ToList()
				})
				.FirstOrDefaultAsync(ct);
			if (preview != null) preview.Blocks = await _blocks.GetListAsync(id, ct);
			return preview;
		}

		private Task<int> BuyerCountAsync(int pageId, CancellationToken ct) => _db.CntPurchases.CountAsync(b => b.PageId == pageId && b.IsPaid, ct);

		/// <summary>只算這張表單會寫入的欄位：別人同時改內容區塊或排程不算衝突，排程自動換了狀態就算</summary>
		private static string VersionOf(CntPage page, IEnumerable<int> tagIds)
			=> ContentVersion.Of(page.Title, page.PageTypeId, page.Status, string.Join(',', tagIds.Order()), page.IsPaidContent, page.Price, page.PreviewLength);

		#endregion

		#region 存檔

		public async Task<(int PageId, List<FieldError> Errors)> CreateAsync(ArticleEditDto form, CancellationToken ct = default)
		{
			var errors = new List<FieldError>();
			var tagIds = form.TagIds.Distinct().ToList();
			await CheckTypeAsync(form, errors, ct);
			await CheckTagsAsync(tagIds, tagIds, errors, ct);
			if (errors.Count > 0) return (0, errors);

			var now = TaiwanTime.Now;
			var page = new CntPage
			{
				Title = form.Title.Trim(),
				PageTypeId = form.PageTypeId!.Value,
				Status = ArticleCodes.Draft,
				CreatedDate = now,
				CntPageTags = tagIds.Select(id => new CntPageTag { TagId = id, CreatedDate = now }).ToList()
			};
			_db.CntPages.Add(page);
			await _db.SaveChangesAsync(ct);
			return (page.PageId, errors);
		}

		public Task<(string Message, List<FieldError> Errors)> SaveAsync(ArticleEditDto form, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				var page = await _db.LockArticleAsync(form.PageId, ct);
				var oldTags = await _db.CntPageTags.Where(t => t.PageId == page.PageId).ToListAsync(ct);
				if (VersionOf(page, oldTags.Select(t => t.TagId)) != form.Version) throw new UserFacingException(UserFacingException.ChangedByOthers);

				var errors = new List<FieldError>();
				await CheckTypeAsync(form, errors, ct);

				var tagIds = form.TagIds.Distinct().ToList();
				var added = tagIds.Except(oldTags.Select(t => t.TagId)).ToList();
				await CheckTagsAsync(tagIds, added, errors, ct);

				if (ArticleCodes.EditableStatuses.All(s => s.Value != form.Status))
					errors.Add(new FieldError(nameof(form.Status), "請選擇狀態"));
				else if (form.Status == ArticleCodes.Published && page.Status != ArticleCodes.Published && !await _db.HasContentAsync(page.PageId, ct))
					errors.Add(new FieldError(nameof(form.Status), "文章還沒有內容，請先加入內容區塊再發布"));
				if (form.IsPaid && form.Price == null) errors.Add(new FieldError(nameof(form.Price), "請填價格"));
				if (errors.Count > 0) return ("", errors);

				var now = TaiwanTime.Now;
				var message = "已儲存";
				if (page.Status != form.Status)
				{
					message += form.Status == ArticleCodes.Published ? "，前台現在看得到這篇文章"
						: page.Status == ArticleCodes.Published ? "，前台不再顯示這篇文章" : "";
					if (form.Status == ArticleCodes.Archived && await BuyerCountAsync(page.PageId, ct) is > 0 and var buyers)
						message += $"，買過的 {buyers:N0} 位會員可以繼續看";
				}
				page.Title = form.Title.Trim();
				page.PageTypeId = form.PageTypeId!.Value;
				page.IsPaidContent = form.IsPaid;
				if (form.IsPaid)
				{
					// 改成免費時留著原本的價格與試閱字數，之後改回付費不用重填
					page.Price = form.Price;
					page.PreviewLength = form.PreviewLength;
				}
				page.SetStatus(form.Status, now);
				_db.CntPageTags.RemoveRange(oldTags.Where(t => !tagIds.Contains(t.TagId)));
				_db.CntPageTags.AddRange(added.Select(id => new CntPageTag { PageId = page.PageId, TagId = id, CreatedDate = now }));
				await _db.SaveChangesAsync(ct);
				return (message + await _db.ScheduleWarningAsync(page, ct), errors);
			}, ct);

		private async Task CheckTypeAsync(ArticleEditDto form, List<FieldError> errors, CancellationToken ct)
		{
			if (!await _db.CntPageTypes.AnyAsync(t => t.PageTypeId == form.PageTypeId, ct))
				errors.Add(new FieldError(nameof(form.PageTypeId), "請選擇分類"));
		}

		/// <param name="added">這次新加的標籤要是啟用中的；原本就選的，停用了也可以留著</param>
		private async Task CheckTagsAsync(List<int> tagIds, List<int> added, List<FieldError> errors, CancellationToken ct)
		{
			if (tagIds.Count == 0) errors.Add(new FieldError(nameof(ArticleEditDto.TagIds), "請至少選一個標籤"));
			else if (tagIds.Count > ArticleEditDto.MaxTags) errors.Add(new FieldError(nameof(ArticleEditDto.TagIds), $"標籤最多 {ArticleEditDto.MaxTags} 個"));
			else if (await _db.CntTags.CountAsync(t => added.Contains(t.TagId) && t.IsActive, ct) != added.Count)
				errors.Add(new FieldError(nameof(ArticleEditDto.TagIds), "選到的標籤剛被停用或刪除，請重新整理後再選"));
		}

		#endregion

		#region 回收桶

		public Task<string> TrashAsync(int id, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				var page = await _db.LockArticleAsync(id, ct);
				page.SetStatus(ArticleCodes.Trashed, TaiwanTime.Now);
				await _db.SaveChangesAsync(ct);
				var cancelled = await _db.CntSchedules.Where(s => s.PageId == id && s.Status == ScheduleCodes.Pending).ExecuteDeleteAsync(ct);
				return "已移到回收桶" + (cancelled == 0 ? "" : $"，還沒執行的 {cancelled} 筆排程一起取消");
			}, ct);

		public Task<string> RestoreAsync(int id, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				(await LockTrashedAsync(id, ct)).SetStatus(ArticleCodes.Draft, TaiwanTime.Now);
				await _db.SaveChangesAsync(ct);
				return "已還原成草稿，要顯示在前台請重新發布";
			}, ct);

		public Task<string> DestroyAsync(int id, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				var page = await LockTrashedAsync(id, ct);
				if (await _db.CntPurchases.AnyAsync(b => b.PageId == id, ct)) throw new UserFacingException("這篇文章有會員的購買紀錄，不能永久刪除");
				if (await _db.CntShareClicks.AnyAsync(s => s.PageId == id, ct)) throw new UserFacingException("這篇文章有分享紀錄，不能永久刪除");

				await _db.CntMedia.Where(m => m.PageBlock.PageId == id).ExecuteDeleteAsync(ct);
				await _db.CntPageBlocks.Where(b => b.PageId == id).ExecuteDeleteAsync(ct);
				await _db.CntPageTags.Where(t => t.PageId == id).ExecuteDeleteAsync(ct);
				await _db.CntSchedules.Where(s => s.PageId == id).ExecuteDeleteAsync(ct);
				await _db.CntPages.Where(p => p.PageId == id).ExecuteDeleteAsync(ct);
				return $"已永久刪除「{page.Title}」";
			}, ct);

		private async Task<CntPage> LockTrashedAsync(int id, CancellationToken ct)
		{
			var page = await _db.LockArticleAsync(id, ct, includeTrashed: true);
			return page.Status == ArticleCodes.Trashed ? page : throw new UserFacingException("這篇文章已經不在回收桶，請重新整理");
		}

		#endregion
	}
}
