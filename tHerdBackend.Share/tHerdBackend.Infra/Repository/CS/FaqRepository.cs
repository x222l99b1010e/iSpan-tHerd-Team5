using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Interfaces.CS;


namespace tHerdBackend.Infra.Repository.CS
{
	/// <summary>
	/// 前台 FAQ 查詢（Dapper，全部參數化）。
	/// 關鍵字一律先跳脫 LIKE 萬用字元（% _ [），當一般文字比對。
	/// </summary>
	public sealed class FaqRepository : IFaqRepository
	{
		private readonly string _connStr;
		public FaqRepository(IConfiguration config)
			=> _connStr = config.GetConnectionString("DefaultConnection")
				?? throw new InvalidOperationException("找不到資料庫連線字串 DefaultConnection");

		/// <summary>LIKE 的萬用字元當成一般文字</summary>
		private static string EscapeLike(string s) =>
			s.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");

		public async Task<List<CategoryWithFaqsDto>> GetListAsync()
		{
			const string sql = @"
SELECT CategoryId, CategoryName, OrderSeq
FROM CS_FaqCategory
WHERE IsActive = 1
ORDER BY OrderSeq, CategoryId;

SELECT FaqId, Title, AnswerHtml, CategoryId, OrderSeq
FROM CS_Faq
WHERE IsActive = 1
ORDER BY CategoryId, OrderSeq, FaqId;";

			using var cn = new SqlConnection(_connStr);
			using var multi = await cn.QueryMultipleAsync(sql);

			var cats = (await multi.ReadAsync<(int CategoryId, string CategoryName, int OrderSeq)>()).ToList();
			var faqs = (await multi.ReadAsync<(int FaqId, string Title, string AnswerHtml, int CategoryId, int OrderSeq)>()).ToList();

			// 先依分類分組一次（O(n)），避免每個分類都掃一次全部 FAQ
			var byCategory = faqs.ToLookup(f => f.CategoryId);

			return cats.Select(c => new CategoryWithFaqsDto
			{
				CategoryId = c.CategoryId,
				CategoryName = c.CategoryName,
				Faqs = byCategory[c.CategoryId]
						   .Select(f => new FaqBriefDto
						   {
							   FaqId = f.FaqId,
							   Title = f.Title,
							   AnswerHtml = f.AnswerHtml
						   }).ToList()
			}).ToList();
		}

		public async Task<List<FaqSearchDto>> SearchAsync(string keyword)
		{
			const string sql = @"
SELECT TOP 20
    f.FaqId, f.Title, f.AnswerHtml, f.CategoryId, c.CategoryName,
    Score =
        (CASE WHEN f.Title      LIKE @kw THEN 10 ELSE 0 END) +
        (CASE WHEN f.AnswerHtml LIKE @kw THEN  4 ELSE 0 END) +
        (CASE WHEN EXISTS (SELECT 1 FROM CS_FaqKeyword k WHERE k.FaqId=f.FaqId AND k.Keyword LIKE @kw) THEN 6 ELSE 0 END)
FROM CS_Faq f
JOIN CS_FaqCategory c ON c.CategoryId = f.CategoryId AND c.IsActive=1
WHERE f.IsActive = 1
  AND (f.Title LIKE @kw OR f.AnswerHtml LIKE @kw OR
       EXISTS (SELECT 1 FROM CS_FaqKeyword k WHERE k.FaqId=f.FaqId AND k.Keyword LIKE @kw))
ORDER BY Score DESC, f.OrderSeq, f.FaqId;";

			using var cn = new SqlConnection(_connStr);
			var rows = await cn.QueryAsync<FaqSearchDto>(sql, new { kw = "%" + EscapeLike(keyword) + "%" });
			return rows.ToList();
		}

		/// <summary>只寫入啟用中的 FAQ；FAQ 不存在或已停用時回 0</summary>
		public async Task<int> AddFeedbackAsync(FaqFeedbackIn input)
		{
			const string sql = @"
INSERT INTO CS_FaqFeedback(FaqId, IsHelpful, UserId, ClientSessionKey)
SELECT @FaqId, @IsHelpful, @UserId, @ClientSessionKey
WHERE EXISTS (SELECT 1 FROM CS_Faq WHERE FaqId = @FaqId AND IsActive = 1);";
			using var cn = new SqlConnection(_connStr);
			return await cn.ExecuteAsync(sql, input);
		}

		public async Task<IEnumerable<FaqSuggestDto>> SuggestAsync(string q, int limit)
		{
			const string sql = @"
SELECT TOP (@limit)
    f.FaqId,
    f.Title,
    c.CategoryName
FROM CS_Faq f
JOIN CS_FaqCategory c ON c.CategoryId = f.CategoryId
WHERE f.IsActive = 1 AND c.IsActive = 1
  AND (f.Title LIKE @kw OR f.AnswerHtml LIKE @kw)
ORDER BY
  CASE WHEN f.Title LIKE @kwStarts THEN 0 ELSE 1 END,
  f.OrderSeq, f.FaqId;";

			var escaped = EscapeLike(q);
			using var cn = new SqlConnection(_connStr);
			return await cn.QueryAsync<FaqSuggestDto>(
				sql,
				new { kw = $"%{escaped}%", kwStarts = $"{escaped}%", limit });
		}

		public async Task<FaqDetailDto?> GetDetailAsync(int id)
		{
			const string sql = @"
SELECT TOP 1
    f.FaqId,
    f.Title,
    f.AnswerHtml,
    c.CategoryName
FROM CS_Faq f
JOIN CS_FaqCategory c ON c.CategoryId = f.CategoryId
WHERE f.IsActive = 1 AND c.IsActive = 1 AND f.FaqId = @id;";
			using var conn = new SqlConnection(_connStr);
			return await conn.QueryFirstOrDefaultAsync<FaqDetailDto>(sql, new { id });
		}

		// 工單 FAQ 分類下拉選單
		public async Task<IEnumerable<FaqCategoryDto>> GetActiveCategoriesAsync()
		{
			const string sql = @"
SELECT CategoryId, CategoryName
FROM CS_FaqCategory
WHERE IsActive = 1
ORDER BY OrderSeq, CategoryId;";

			using var cn = new SqlConnection(_connStr);
			var rows = await cn.QueryAsync<FaqCategoryDto>(sql);
			return rows.ToList();
		}

		// === ChatService 使用 ===
		public async Task<FaqSearchDto?> SearchByKeywordAsync(string keyword)
		{
			const string sql = @"
SELECT TOP 1
    f.FaqId, f.Title, f.AnswerHtml, f.CategoryId, c.CategoryName,
    Score =
        (CASE WHEN f.Title      LIKE @kw THEN 10 ELSE 0 END) +
        (CASE WHEN f.AnswerHtml LIKE @kw THEN  4 ELSE 0 END)
FROM CS_Faq f
JOIN CS_FaqCategory c ON c.CategoryId = f.CategoryId AND c.IsActive = 1
WHERE f.IsActive = 1
  AND (f.Title LIKE @kw OR f.AnswerHtml LIKE @kw)
ORDER BY Score DESC, f.OrderSeq, f.FaqId;";

			using var cn = new SqlConnection(_connStr);
			return await cn.QueryFirstOrDefaultAsync<FaqSearchDto>(sql, new { kw = "%" + EscapeLike(keyword) + "%" });
		}
	}
}
