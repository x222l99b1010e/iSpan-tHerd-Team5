using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.CS;
using tHerdBackend.Services.Common;

namespace tHerdBackend.Services.CS
{
	/// <summary>
	/// 前台 FAQ。答案 HTML 前台用 v-html 顯示，讀出時一律經過白名單過濾（舊資料存檔時沒過濾）。
	/// </summary>
	public sealed class FaqService : IFaqService
	{
		public const int MaxKeywordLength = 100;
		public const int MaxSuggestLimit = 20;
		public const int MaxSessionKeyLength = 100;

		private readonly IFaqRepository _repo;
		public FaqService(IFaqRepository repo) => _repo = repo;

		public async Task<List<CategoryWithFaqsDto>> GetListAsync()
		{
			var list = await _repo.GetListAsync();
			foreach (var faq in list.SelectMany(c => c.Faqs))
				faq.AnswerHtml = HtmlWhitelist.Sanitize(faq.AnswerHtml);
			return list;
		}

		public async Task<List<FaqSearchDto>> SearchAsync(string keyword)
		{
			keyword = NormalizeKeyword(keyword);
			if (keyword.Length == 0)
				return new List<FaqSearchDto>();

			var rows = await _repo.SearchAsync(keyword);
			foreach (var r in rows)
				r.AnswerHtml = HtmlWhitelist.Sanitize(r.AnswerHtml);
			return rows;
		}

		/// <summary>寫入回饋。userNumberId 由呼叫端依登入身分帶入，不採用前端送的值。</summary>
		public async Task AddFeedbackAsync(FaqFeedbackIn input)
		{
			if (input is null || input.FaqId <= 0)
				throw new UserFacingException("找不到該常見問題");

			var key = input.ClientSessionKey?.Trim();
			if (key != null && key.Length > MaxSessionKeyLength)
				throw new UserFacingException("資料格式不正確");
			input.ClientSessionKey = string.IsNullOrEmpty(key) ? null : key;

			var affected = await _repo.AddFeedbackAsync(input);
			if (affected <= 0) throw new UserFacingException("找不到該常見問題");
		}

		public Task<IEnumerable<FaqSuggestDto>> SuggestAsync(string q, int limit)
		{
			q = NormalizeKeyword(q);
			if (q.Length == 0)
				return Task.FromResult(Enumerable.Empty<FaqSuggestDto>());
			return _repo.SuggestAsync(q, Math.Clamp(limit, 1, MaxSuggestLimit));
		}

		public async Task<FaqDetailDto?> GetDetailAsync(int id)
		{
			if (id <= 0) return null;
			var dto = await _repo.GetDetailAsync(id);
			if (dto != null) dto.AnswerHtml = HtmlWhitelist.Sanitize(dto.AnswerHtml);
			return dto;
		}

		// 工單 faqcategory 下拉選單
		public Task<IEnumerable<FaqCategoryDto>> GetActiveCategoriesAsync()
			=> _repo.GetActiveCategoriesAsync();

		private static string NormalizeKeyword(string? keyword)
		{
			var k = keyword?.Trim() ?? "";
			return k.Length > MaxKeywordLength ? k[..MaxKeywordLength] : k;
		}
	}
}
