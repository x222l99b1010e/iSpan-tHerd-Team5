using System.Globalization;
using System.Linq.Expressions;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;

namespace tHerdBackend.MKT.Rcl.Areas.MKT.Utils
{
    // 優惠券、活動、廣告三個清單共用：查詢參數、共用欄位、狀態分類與伺服器分頁
    public class MktListRequest
    {
        private const int MaxKeywordLength = 50;

        public int Draw { get; set; }
        public int Start { get; set; }
        public int Length { get; set; }
        public string? Tab { get; set; }
        public string? Keyword { get; set; }
        public string? Sort { get; set; }
        public string? Dir { get; set; }

        // 空白視為沒有關鍵字，過長的截掉
        public string? CleanKeyword()
        {
            var keyword = Keyword?.Trim();
            if (string.IsNullOrEmpty(keyword)) return null;
            return keyword.Length > MaxKeywordLength ? keyword[..MaxKeywordLength] : keyword;
        }
    }

    // 各清單再加自己的欄位。Enabled、StartDate、EndDate 只給查詢用，畫面拿到的是下面整理好的值
    public abstract class MktListRow
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;

        [JsonIgnore] public bool Enabled { get; set; }
        [JsonIgnore] public DateTime StartDate { get; set; }
        [JsonIgnore] public DateTime? EndDate { get; set; }

        public string State { get; set; } = string.Empty;
        public string Start => Format(StartDate);
        public string? End => EndDate.HasValue ? Format(EndDate.Value) : null;
        public bool EndBeforeStart => EndDate < StartDate;

        protected virtual string DateFormat => "yyyy/MM/dd HH:mm";

        private string Format(DateTime value) => value.ToString(DateFormat, CultureInfo.InvariantCulture);
    }

    // 起訖只填日期的清單（活動、廣告）：結束日當天整天有效（前台用 MktLiveFilter，同一個界線）
    public abstract class MktDayRow : MktListRow
    {
        protected override string DateFormat => "yyyy/MM/dd";
    }

    public static class MktList
    {
        // 清單每頁筆數只接受這幾個值
        private static readonly int[] PageSizes = { 10, 25, 50, 100 };

        public static IOrderedQueryable<T> OrderByDirection<T, TKey>(this IQueryable<T> query, Expression<Func<T, TKey>> key, bool ascending)
            => ascending ? query.OrderBy(key) : query.OrderByDescending(key);

        // 分類看實際能不能使用：停用 > 已結束 > 尚未開始 > 進行中，每筆只會落在一類。
        // 回傳 DataTables 伺服器分頁要的格式，外加各分類筆數。
        // extraSort 處理各清單自己的排序欄位，不認得的欄位回 null
        public static async Task<object> ToMktListAsync<TRow>(
            this IQueryable<TRow> query,
            MktListRequest request,
            Func<IQueryable<TRow>, string?, bool, IOrderedQueryable<TRow>?>? extraSort = null)
            where TRow : MktListRow
        {
            var now = DateTime.Now;
            // 結束時間早於這個界線才算已結束
            var endCutoff = typeof(MktDayRow).IsAssignableFrom(typeof(TRow)) ? now.Date : now;

            // 各分類筆數一次查完（沒有任何資料時查不到群組，全部當 0）
            var sum = await query
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    All = g.Count(),
                    Disabled = g.Count(r => !r.Enabled),
                    Ended = g.Count(r => r.Enabled && r.EndDate < endCutoff),
                    Upcoming = g.Count(r => r.Enabled && (r.EndDate == null || r.EndDate >= endCutoff) && r.StartDate > now)
                })
                .FirstOrDefaultAsync();
            var all = sum?.All ?? 0;
            var disabled = sum?.Disabled ?? 0;
            var ended = sum?.Ended ?? 0;
            var upcoming = sum?.Upcoming ?? 0;
            var active = all - disabled - ended - upcoming;

            int total;
            switch (request.Tab)
            {
                case "all":
                    total = all;
                    break;
                case "disabled":
                    total = disabled;
                    query = query.Where(r => !r.Enabled);
                    break;
                case "ended":
                    total = ended;
                    query = query.Where(r => r.Enabled && r.EndDate < endCutoff);
                    break;
                case "upcoming":
                    total = upcoming;
                    query = query.Where(r => r.Enabled && (r.EndDate == null || r.EndDate >= endCutoff) && r.StartDate > now);
                    break;
                default:
                    total = active;
                    query = query.Where(r => r.Enabled && r.StartDate <= now && (r.EndDate == null || r.EndDate >= endCutoff));
                    break;
            }

            var asc = request.Dir == "asc";
            var ordered = extraSort?.Invoke(query, request.Sort, asc)
                ?? (request.Sort == "name"
                    ? query.OrderByDirection(r => r.Name, asc)
                    : query.OrderByDirection(r => r.StartDate, asc));

            var rows = await ordered
                .ThenByDescending(r => r.Id) // 同值時順序固定，換頁不會重複或漏掉
                .Skip(Math.Max(request.Start, 0))
                .Take(PageSizes.Contains(request.Length) ? request.Length : PageSizes[0])
                .ToListAsync();

            foreach (var row in rows)
            {
                row.State = !row.Enabled ? "disabled"
                    : row.EndDate < endCutoff ? "ended"
                    : row.StartDate > now ? "upcoming"
                    : "active";
            }

            return new
            {
                draw = request.Draw,
                recordsTotal = total,
                recordsFiltered = total,
                data = rows,
                counts = new { active, upcoming, ended, disabled, all }
            };
        }
    }
}
