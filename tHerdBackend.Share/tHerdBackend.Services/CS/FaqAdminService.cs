using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.CS;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.Common;

namespace tHerdBackend.Services.CS
{
	public class FaqAdminService : IFaqAdminService
	{
		private const string NotFound = "找不到這筆 FAQ，可能已經被刪除，請重新整理";
		private const int PreviewLength = 200;

		/// <summary>自動排在最後面時的間隔，中間才插得進新的</summary>
		private const int OrderStep = 10;

		private readonly tHerdDBContext _db;

		public FaqAdminService(tHerdDBContext db) => _db = db;

		#region FAQ

		public Task<List<FaqCategoryOptionDto>> GetCategoriesAsync(CancellationToken ct = default)
			=> _db.CsFaqCategories.AsNoTracking()
				.OrderBy(c => c.OrderSeq).ThenBy(c => c.CategoryId)
				.Select(c => new FaqCategoryOptionDto(c.CategoryId, c.CategoryName, c.IsActive))
				.ToListAsync(ct);

		public async Task<(int Total, int Filtered, List<FaqRowDto> Rows, Dictionary<string, int> Counts)> GetListAsync(FaqFilter filter, ListQuery list, CancellationToken ct = default)
		{
			var faqs = _db.CsFaqs.AsNoTracking();
			var total = await faqs.CountAsync(ct);
			if (filter.CategoryId is { } categoryId) faqs = faqs.Where(f => f.CategoryId == categoryId);
			var keyword = filter.Keyword?.Trim();
			if (!string.IsNullOrEmpty(keyword))
				faqs = faqs.Where(f => f.Title.Contains(keyword) || f.AnswerHtml.Contains(keyword) || f.CsFaqKeywords.Any(k => k.Keyword.Contains(keyword)));

			var all = await faqs.CountAsync(ct);
			var active = await faqs.CountAsync(f => f.IsActive, ct);
			var counts = new Dictionary<string, int> { [FaqFilter.All] = all, [FaqFilter.Active] = active, [FaqFilter.Inactive] = all - active };
			if (filter.Tab is FaqFilter.Active or FaqFilter.Inactive)
			{
				var isActive = filter.Tab == FaqFilter.Active;
				faqs = faqs.Where(f => f.IsActive == isActive);
			}

			var sorted = list.SortBy switch
			{
				"title" => faqs.Sort(f => f.Title, list.Descending),
				"orderSeq" => faqs.Sort(f => f.OrderSeq, list.Descending),
				"changedDate" => faqs.Sort(f => f.RevisedDate ?? f.CreatedDate, list.Descending),
				// 和前台的順序一樣：先分類、再排序
				_ => faqs.Sort(f => f.Category.OrderSeq, list.SortBy == "category" && list.Descending).ThenBy(f => f.CategoryId).ThenBy(f => f.OrderSeq)
			};
			var rows = await sorted.ThenBy(f => f.FaqId)
				.Skip(list.Start).Take(list.Length)
				.Select(f => new FaqRowDto
				{
					FaqId = f.FaqId,
					Title = f.Title,
					Answer = f.AnswerHtml,
					Category = f.Category.CategoryName,
					CategoryIsActive = f.Category.IsActive,
					OrderSeq = f.OrderSeq,
					// 搜尋到的關鍵字排前面，清單收起其他關鍵字時還看得到
					Keywords = f.CsFaqKeywords.OrderByDescending(k => !string.IsNullOrEmpty(keyword) && k.Keyword.Contains(keyword)).ThenBy(k => k.Keyword).Select(k => k.Keyword).ToList(),
					IsActive = f.IsActive,
					ChangedDate = f.RevisedDate ?? f.CreatedDate
				})
				.ToListAsync(ct);
			foreach (var row in rows)
			{
				var text = HtmlWhitelist.ToText(row.Answer);
				row.Answer = text.Length > PreviewLength ? text[..PreviewLength] + "…" : text;
			}
			return (total, counts[filter.Tab is { } tab && counts.ContainsKey(tab) ? tab : FaqFilter.All], rows, counts);
		}

		public async Task<FaqFormDto?> GetFormAsync(int? id, CancellationToken ct = default)
		{
			var form = new FaqFormDto();
			if (id != null)
			{
				var faq = await _db.CsFaqs.AsNoTracking().Include(f => f.CsFaqKeywords).FirstOrDefaultAsync(f => f.FaqId == id, ct);
				if (faq == null) return null;
				form = new FaqFormDto
				{
					FaqId = faq.FaqId,
					Version = VersionOf(faq),
					Title = faq.Title,
					AnswerHtml = HtmlWhitelist.Sanitize(faq.AnswerHtml),
					CategoryId = faq.CategoryId,
					OrderSeq = faq.OrderSeq,
					Keywords = faq.CsFaqKeywords.Select(k => k.Keyword).Order().ToList(),
					IsActive = faq.IsActive,
					HelpfulCount = await _db.CsFaqFeedbacks.CountAsync(b => b.FaqId == id && b.IsHelpful, ct),
					UnhelpfulCount = await _db.CsFaqFeedbacks.CountAsync(b => b.FaqId == id && !b.IsHelpful, ct),
					PublishedDate = faq.LastPublishedTime,
					CreatedDate = faq.CreatedDate,
					RevisedDate = faq.RevisedDate
				};
			}
			form.Categories = await GetCategoriesAsync(ct);
			return form;
		}

		// 關鍵字也可以在關鍵字頁改，不會動到 FAQ 的異動時間，要一起算
		private static string VersionOf(CsFaq faq)
			=> ContentVersion.Of(faq.RevisedDate ?? faq.CreatedDate, string.Join('\n', faq.CsFaqKeywords.Select(k => k.Keyword).Order(StringComparer.Ordinal)));

		public Task<(string Message, List<FieldError> Errors)> SaveAsync(FaqEditDto form, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				var errors = new List<FieldError>();
				var html = CheckAnswer(form.AnswerHtml, errors);
				var keywords = CheckKeywords(form.Keywords, errors);

				// 鎖住分類，同一個分類的排序才不會同時配到同一個號碼
				var category = await _db.CsFaqCategories
					.FromSql($"SELECT * FROM CS_FaqCategory WITH (UPDLOCK) WHERE CategoryId = {form.CategoryId}")
					.FirstOrDefaultAsync(ct);
				if (category == null) errors.Add(new FieldError(nameof(form.CategoryId), "這個分類已經被刪除，請換一個"));

				CsFaq? faq = null;
				if (form.FaqId != 0)
				{
					faq = await _db.CsFaqs.Include(f => f.CsFaqKeywords).FirstOrDefaultAsync(f => f.FaqId == form.FaqId, ct) ?? throw new UserFacingException(NotFound);
					if (VersionOf(faq) != form.Version) throw new UserFacingException(UserFacingException.ChangedByOthers);
				}

				var order = category == null ? 0 : await CheckOrderAsync(form, errors, ct);
				if (errors.Count > 0) return ("", errors);

				var now = TaiwanTime.Now;
				if (faq == null)
				{
					faq = new CsFaq { CreatedDate = now };
					_db.CsFaqs.Add(faq);
				}
				if (form.IsActive && !faq.IsActive) faq.LastPublishedTime = now;
				faq.Title = form.Title.Trim();
				faq.AnswerHtml = html;
				faq.CategoryId = form.CategoryId!.Value;
				faq.OrderSeq = order;
				faq.IsActive = form.IsActive;
				faq.RevisedDate = now;
				SetKeywords(faq, keywords, now);
				try
				{
					await _db.SaveChangesAsync(ct);
				}
				catch (DbUpdateException ex) when (SqlErrors.IsDuplicate(ex))
				{
					throw new UserFacingException("排序或關鍵字剛被別人用掉了，請再儲存一次");
				}
				return ($"「{faq.Title}」已儲存" + (faq.IsActive && !category!.IsActive ? HiddenByCategory(category.CategoryName) : ""), errors);
			}, ct);

		private static string HiddenByCategory(string category) => $"\n分類「{category}」是停用的，前台還看不到這筆 FAQ";

		private static string CheckAnswer(string? answer, List<FieldError> errors)
		{
			if ((answer?.Length ?? 0) > HtmlWhitelist.MaxLength)
			{
				errors.Add(new FieldError(nameof(FaqEditDto.AnswerHtml), $"答案太長，最多 {HtmlWhitelist.MaxLength:N0} 字（含格式）"));
				return "";
			}
			var html = HtmlWhitelist.Sanitize(answer);
			if (HtmlWhitelist.ToText(html).Length == 0 && !html.Contains("<img", StringComparison.OrdinalIgnoreCase))
				errors.Add(new FieldError(nameof(FaqEditDto.AnswerHtml), "請填答案"));
			return html;
		}

		private static List<string> CheckKeywords(List<string>? input, List<FieldError> errors)
		{
			var keywords = (input ?? [])
				.Select(k => k?.Trim() ?? "")
				.Where(k => k.Length > 0)
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.ToList();
			if (keywords.Count > FaqEditDto.MaxKeywords) errors.Add(new FieldError(nameof(FaqEditDto.Keywords), $"關鍵字最多 {FaqEditDto.MaxKeywords} 個"));
			if (keywords.Any(k => k.Length > FaqEditDto.KeywordLength)) errors.Add(new FieldError(nameof(FaqEditDto.Keywords), $"每個關鍵字最多 {FaqEditDto.KeywordLength} 字"));
			return keywords;
		}

		/// <summary>同一個分類的排序不能重複；沒填就排在最後面</summary>
		private async Task<int> CheckOrderAsync(FaqEditDto form, List<FieldError> errors, CancellationToken ct)
		{
			var others = _db.CsFaqs.AsNoTracking().Where(f => f.CategoryId == form.CategoryId && f.FaqId != form.FaqId);
			var next = (await others.MaxAsync(f => (int?)f.OrderSeq, ct) ?? 0) + OrderStep;
			if (form.OrderSeq is not { } order) return next;

			var used = await others.Where(f => f.OrderSeq == order).Select(f => f.Title).FirstOrDefaultAsync(ct);
			if (used != null) errors.Add(new FieldError(nameof(form.OrderSeq), $"這個分類的 {order} 已經給「{used}」用了，可以改填 {next}，或留空排在最後面"));
			return order;
		}

		private void SetKeywords(CsFaq faq, List<string> keywords, DateTime now)
		{
			foreach (var old in faq.CsFaqKeywords.Where(k => !keywords.Contains(k.Keyword, StringComparer.OrdinalIgnoreCase)).ToList())
				_db.CsFaqKeywords.Remove(old);
			var existing = faq.CsFaqKeywords.Select(k => k.Keyword).ToHashSet(StringComparer.OrdinalIgnoreCase);
			foreach (var keyword in keywords.Where(k => !existing.Contains(k)))
				faq.CsFaqKeywords.Add(new CsFaqKeyword { Keyword = keyword, CreatedDate = now });
		}

		public async Task<string> SetActiveAsync(int id, bool isActive, CancellationToken ct = default)
		{
			var faq = await _db.CsFaqs.Include(f => f.Category).FirstOrDefaultAsync(f => f.FaqId == id, ct) ?? throw new UserFacingException(NotFound);
			if (faq.IsActive != isActive)
			{
				faq.IsActive = isActive;
				faq.RevisedDate = TaiwanTime.Now;
				if (isActive) faq.LastPublishedTime = faq.RevisedDate;
				await _db.SaveChangesAsync(ct);
			}
			return isActive ? "已啟用" + (faq.Category.IsActive ? "" : HiddenByCategory(faq.Category.CategoryName)) : "已停用";
		}

		public Task<string> DeleteAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				var faqs = await _db.CsFaqs.AsNoTracking()
					.Where(f => ids.Contains(f.FaqId))
					.Select(f => new { f.FaqId, f.Title, Feedbacks = f.CsFaqFeedbacks.Count, Chats = f.CsChatMessages.Count + f.CsChatSessions.Count + f.CsAutoReplyRules.Count })
					.ToListAsync(ct);
				if (faqs.Count == 0) throw new UserFacingException(NotFound);

				var removable = faqs.Where(f => f.Feedbacks + f.Chats == 0).Select(f => f.FaqId).ToList();
				var kept = faqs.Where(f => f.Feedbacks + f.Chats > 0)
					.Select(f => $"「{f.Title}」" + (f.Feedbacks > 0 ? $"有 {f.Feedbacks} 筆會員回饋" : "有聊天紀錄"))
					.ToList();
				var reason = kept.Count == 0 ? "" : $"{string.Join('\n', kept)}\n這些不能刪除，不要顯示的話請改用停用";
				if (removable.Count == 0) throw new UserFacingException(reason);
				try
				{
					await _db.CsFaqKeywords.Where(k => removable.Contains(k.FaqId)).ExecuteDeleteAsync(ct);
					await _db.CsFaqs.Where(f => removable.Contains(f.FaqId)).ExecuteDeleteAsync(ct);
				}
				catch (Exception ex) when (SqlErrors.IsForeignKey(ex))
				{
					throw new UserFacingException("剛好有會員送出回饋，請重新整理後再試");
				}
				return $"已刪除 {removable.Count} 筆 FAQ" + (reason.Length == 0 ? "" : "\n" + reason);
			}, ct);

		#endregion

		#region 關鍵字

		public async Task<(int Total, int Filtered, List<FaqKeywordRowDto> Rows)> GetKeywordsAsync(string? search, ListQuery list, CancellationToken ct = default)
		{
			var keywords = _db.CsFaqKeywords.AsNoTracking();
			var total = await keywords.Select(k => k.Keyword).Distinct().CountAsync(ct);
			search = search?.Trim();
			if (!string.IsNullOrEmpty(search))
			{
				// 先找出符合的關鍵字，再取整組，才看得到同一個關鍵字掛在哪些 FAQ
				var matched = keywords.Where(k => k.Keyword.Contains(search) || k.Faq.Title.Contains(search)).Select(k => k.Keyword);
				keywords = keywords.Where(k => matched.Contains(k.Keyword));
			}

			var groups = keywords.GroupBy(k => k.Keyword).Select(g => new { Keyword = g.Key, Created = g.Min(k => k.CreatedDate) });
			var filtered = await groups.CountAsync(ct);
			var sorted = list.SortBy == "createdDate"
				? groups.Sort(g => g.Created, list.Descending).ThenBy(g => g.Keyword)
				: groups.Sort(g => g.Keyword, list.SortBy == "keyword" && list.Descending);
			var page = await sorted.Skip(list.Start).Take(list.Length).ToListAsync(ct);

			var names = page.ConvertAll(g => g.Keyword);
			var titles = (await _db.CsFaqKeywords.AsNoTracking()
					.Where(k => names.Contains(k.Keyword))
					.Select(k => new { k.Keyword, k.Faq.Title })
					.ToListAsync(ct))
				.ToLookup(k => k.Keyword, k => k.Title, StringComparer.OrdinalIgnoreCase);
			return (total, filtered, page.ConvertAll(g => new FaqKeywordRowDto { Keyword = g.Keyword, CreatedDate = g.Created, Faqs = titles[g.Keyword].Order().ToList() }));
		}

		public async Task<FaqKeywordFormDto?> GetKeywordFormAsync(string? keyword, CancellationToken ct = default)
		{
			var form = new FaqKeywordFormDto();
			if (keyword != null)
			{
				var rows = await _db.CsFaqKeywords.AsNoTracking().Where(k => k.Keyword == keyword).ToListAsync(ct);
				if (rows.Count == 0) return null;
				form.Original = form.Keyword = rows[0].Keyword;
				form.Version = VersionOf(rows);
				form.FaqIds = rows.ConvertAll(k => k.FaqId);
			}
			form.Faqs = await _db.CsFaqs.AsNoTracking()
				.OrderBy(f => f.Category.OrderSeq).ThenBy(f => f.CategoryId).ThenBy(f => f.OrderSeq)
				.Select(f => new FaqOptionDto(f.FaqId, f.Title, f.Category.CategoryName, f.IsActive))
				.ToListAsync(ct);
			return form;
		}

		private static string VersionOf(List<CsFaqKeyword> rows) => ContentVersion.Of(string.Join(',', rows.Select(k => k.FaqId).Order()));

		public Task<(string Message, List<FieldError> Errors)> SaveKeywordAsync(FaqKeywordEditDto form, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				var keyword = form.Keyword.Trim();
				var errors = new List<FieldError>();
				var ids = form.FaqIds.Distinct().ToList();
				if (ids.Count == 0) errors.Add(new FieldError(nameof(form.FaqIds), "請至少選一筆 FAQ"));
				else if (await _db.CsFaqs.CountAsync(f => ids.Contains(f.FaqId), ct) != ids.Count)
					errors.Add(new FieldError(nameof(form.FaqIds), "選到的 FAQ 有的已經被刪除，請重新打開再選"));

				var rows = new List<CsFaqKeyword>();
				if (!string.IsNullOrEmpty(form.Original))
				{
					rows = await _db.CsFaqKeywords.Where(k => k.Keyword == form.Original).ToListAsync(ct);
					if (rows.Count == 0 || VersionOf(rows) != form.Version) throw new UserFacingException(UserFacingException.ChangedByOthers);
				}
				var renamed = !string.Equals(keyword, form.Original, StringComparison.OrdinalIgnoreCase);
				if (renamed && await _db.CsFaqKeywords.AnyAsync(k => k.Keyword == keyword, ct))
					errors.Add(new FieldError(nameof(form.Keyword), "已經有這個關鍵字，請直接修改那一個"));
				if (errors.Count > 0) return ("", errors);

				_db.CsFaqKeywords.RemoveRange(rows.Where(k => !ids.Contains(k.FaqId)));
				foreach (var row in rows.Where(k => ids.Contains(k.FaqId))) row.Keyword = keyword;
				var now = TaiwanTime.Now;
				foreach (var id in ids.Except(rows.Select(k => k.FaqId))) _db.CsFaqKeywords.Add(new CsFaqKeyword { FaqId = id, Keyword = keyword, CreatedDate = now });
				try
				{
					await _db.SaveChangesAsync(ct);
				}
				catch (DbUpdateException ex) when (SqlErrors.IsDuplicate(ex))
				{
					throw new UserFacingException("這個關鍵字剛被別人新增了，請重新整理後再修改");
				}
				return ($"關鍵字「{keyword}」已儲存", errors);
			}, ct);

		public async Task<string> DeleteKeywordsAsync(IReadOnlyCollection<string> keywords, CancellationToken ct = default)
		{
			var rows = _db.CsFaqKeywords.Where(k => keywords.Contains(k.Keyword));
			var found = await rows.Select(k => k.Keyword).Distinct().CountAsync(ct);
			if (found == 0) throw new UserFacingException("找不到這個關鍵字，可能已經被刪除，請重新整理");
			await rows.ExecuteDeleteAsync(ct);
			return $"已刪除 {found} 個關鍵字";
		}

		#endregion
	}
}
