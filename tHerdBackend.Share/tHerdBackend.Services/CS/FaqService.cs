using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.Common;
using tHerdBackend.Services.Common.SYS;

namespace tHerdBackend.Services.CS
{
	/// <summary>前台的常見問題、搜尋與智能客服。後台管理在 FaqAdminService</summary>
	public class FaqService
	{
		private const string CacheKey = "cs:faqs";
		private static readonly TimeSpan CacheTime = TimeSpan.FromMinutes(1);

		private const int MaxQueryLength = 200;
		private const int MaxResults = 20;
		private const int SuggestedCount = 3;
		private static readonly string[] HumanWords = ["人工", "真人", "客服"];

		private readonly tHerdDBContext _db;
		private readonly IMemoryCache _cache;

		public FaqService(tHerdDBContext db, IMemoryCache cache)
		{
			_db = db;
			_cache = cache;
		}

		public async Task<List<FaqGroupDto>> GetGroupsAsync(CancellationToken ct = default)
			=> (await GetArticlesAsync(ct))
				.GroupBy(a => (a.CategoryId, a.Faq.CategoryName))
				.Select(g => new FaqGroupDto(g.Key.CategoryId, g.Key.CategoryName, g.Select(a => a.Faq).ToList()))
				.ToList();

		public async Task<List<FaqDto>> SearchAsync(string? keyword, int limit, CancellationToken ct = default)
			=> (await FindAsync(Clean(keyword), ct)).Take(Math.Clamp(limit, 1, MaxResults)).Select(hit => hit.Faq).ToList();

		/// <summary>智能客服：回答最相關的幾則常見問題，不會假裝已經轉給真人</summary>
		public async Task<FaqReplyDto> AskAsync(string? message, CancellationToken ct = default)
		{
			var text = Clean(message);
			// 提到「人工」「客服」不一定是要找人（人工色素、客服時間），先找常見問題，找到的話另外附上聯絡方式
			var asksForPerson = HumanWords.Any(text.Contains);
			var hits = FaqMatcher.Parse(text).Terms.Count == 0 ? [] : await FindAsync(text, ct);
			if (hits.Count == 0)
			{
				if (asksForPerson)
					return new FaqReplyDto("要找客服人員的話，可以用即時客服對話，或填寫客服表單，回覆會寄到您的信箱。", [], true);
				return FaqMatcher.Parse(text).Terms.Count == 0
					? new FaqReplyDto("請告訴我您想問的事，例如「運費多少」「怎麼取消訂單」。", [], false)
					: new FaqReplyDto("找不到相關的常見問題。可以換個說法再問一次，或直接找客服人員。", [], true);
			}

			// 分數差太多的多半只是剛好提到同一個詞
			var related = hits.Where(hit => hit.Score * 3 >= hits[0].Score).Take(SuggestedCount).Select(hit => hit.Faq).ToList();
			return new FaqReplyDto("這些常見問題可能有幫助：", related, asksForPerson);
		}

		/// <summary>記下這則常見問題有沒有幫助。同一個人對同一則只算一次，再按就是改答案</summary>
		public Task AddFeedbackAsync(int faqId, bool isHelpful, int? userId, string? guestId, CancellationToken ct = default)
		{
			if (userId == null && string.IsNullOrEmpty(guestId)) throw new UserFacingException("沒有訪客編號，請重新整理後再試");
			return _db.InTransactionAsync(async () =>
			{
				// 鎖住這一則，同一個人連按兩次才不會變成兩筆
				if (await _db.CsFaqs.FromSql($"SELECT * FROM CS_Faq WITH (UPDLOCK) WHERE FaqId = {faqId}").AsNoTracking().FirstOrDefaultAsync(ct) is not { IsActive: true })
					throw new UserFacingException("這則常見問題已經下架了");

				var feedbacks = _db.CsFaqFeedbacks.Where(f => f.FaqId == faqId);
				feedbacks = userId != null ? feedbacks.Where(f => f.UserId == userId) : feedbacks.Where(f => f.UserId == null && f.ClientSessionKey == guestId);
				var feedback = await feedbacks.FirstOrDefaultAsync(ct);
				if (feedback == null)
				{
					feedback = new CsFaqFeedback { FaqId = faqId, UserId = userId, ClientSessionKey = userId == null ? guestId : null };
					_db.CsFaqFeedbacks.Add(feedback);
				}
				feedback.IsHelpful = isHelpful;
				feedback.CreatedDate = TaiwanTime.Now;
				return await _db.SaveChangesAsync(ct);
			}, ct);
		}

		private static string Clean(string? text)
		{
			var clean = text?.Trim() ?? "";
			return clean.Length <= MaxQueryLength ? clean : throw new UserFacingException($"請簡短一點，最多 {MaxQueryLength} 字");
		}

		private async Task<List<(FaqDto Faq, int Score)>> FindAsync(string text, CancellationToken ct)
		{
			var query = FaqMatcher.Parse(text);
			return (await GetArticlesAsync(ct))
				.Select(article => (article.Faq, Score: FaqMatcher.Score(article, query)))
				.Where(hit => hit.Score > 0)
				.OrderByDescending(hit => hit.Score)
				.ToList();
		}

		// 數量不多，整份放在記憶體比對；後台改了之後最慢一分鐘看得到
		private async Task<List<FaqArticle>> GetArticlesAsync(CancellationToken ct)
			=> (await _cache.GetOrCreateAsync(CacheKey, async entry =>
			{
				entry.AbsoluteExpirationRelativeToNow = CacheTime;
				var rows = await _db.CsFaqs.AsNoTracking()
					.Where(f => f.IsActive && f.Category.IsActive)
					.OrderBy(f => f.Category.OrderSeq).ThenBy(f => f.CategoryId).ThenBy(f => f.OrderSeq).ThenBy(f => f.FaqId)
					.Select(f => new { f.FaqId, f.Title, f.AnswerHtml, f.CategoryId, f.Category.CategoryName, Keywords = f.CsFaqKeywords.Select(k => k.Keyword).ToList() })
					.ToListAsync(ct);
				var answers = rows.ToDictionary(f => f.FaqId, f => HtmlWhitelist.Sanitize(f.AnswerHtml));
				var hidden = await _db.SysAssetFiles.AsNoTracking().HiddenInAsync(answers.Values, ct);
				return rows.ConvertAll(f => new FaqArticle(
					new FaqDto(f.FaqId, f.Title, f.CategoryName, AssetImages.Without(answers[f.FaqId], hidden)),
					f.CategoryId,
					FaqMatcher.Simplify(f.Title),
					FaqMatcher.Normalize(f.CategoryName),
					FaqMatcher.Normalize(HtmlWhitelist.ToText(f.AnswerHtml)),
					f.Keywords.Select(FaqMatcher.Simplify).Where(k => k.Length > 0).Distinct().ToList()));
			}))!;
	}
}
