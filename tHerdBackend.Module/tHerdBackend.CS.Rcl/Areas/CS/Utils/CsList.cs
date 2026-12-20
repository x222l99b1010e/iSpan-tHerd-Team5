using System.Globalization;
using System.Linq.Expressions;

namespace tHerdBackend.CS.Rcl.Areas.CS.Utils
{
    /// <summary>FAQ、FAQ 分類、關鍵字三個清單共用的查詢參數（DataTables 伺服器分頁）</summary>
    public class CsListRequest
    {
        private const int MaxKeywordLength = 50;

        // 每頁筆數只接受這幾個值
        private static readonly int[] PageSizes = { 10, 25, 50, 100 };

        public int Draw { get; set; }
        public int Start { get; set; }
        public int Length { get; set; }
        public string? Keyword { get; set; }
        public string? Sort { get; set; }
        public string? Dir { get; set; }

        public bool Ascending => Dir == "asc";
        public int Skip => Math.Max(Start, 0);
        public int Take => PageSizes.Contains(Length) ? Length : PageSizes[0];

        /// <summary>空白視為沒有關鍵字，過長的截掉</summary>
        public string? CleanKeyword()
        {
            var keyword = Keyword?.Trim();
            if (string.IsNullOrEmpty(keyword)) return null;
            return keyword.Length > MaxKeywordLength ? keyword[..MaxKeywordLength] : keyword;
        }

        /// <summary>DataTables 要的回應格式</summary>
        public object Result<T>(int total, IEnumerable<T> rows) =>
            new { draw = Draw, recordsTotal = total, recordsFiltered = total, data = rows };

        public static string Format(DateTime value) => value.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture);

        public static string? Format(DateTime? value) => value.HasValue ? Format(value.Value) : null;
    }

    public static class CsListExtensions
    {
        public static IOrderedQueryable<T> OrderByDirection<T, TKey>(this IQueryable<T> query, Expression<Func<T, TKey>> key, bool ascending)
            => ascending ? query.OrderBy(key) : query.OrderByDescending(key);
    }
}
