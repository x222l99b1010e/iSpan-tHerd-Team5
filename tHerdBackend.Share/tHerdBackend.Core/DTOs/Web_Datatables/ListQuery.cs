using System.Linq.Expressions;

namespace tHerdBackend.Core.Web_Datatables
{
	/// <summary>
	/// DataTables 清單請求整理成查詢條件：筆數、關鍵字有上限，排序欄位是前端 columns[].data 的名稱
	/// </summary>
	public sealed record ListQuery(int Draw, int Start, int Length, string? Keyword, string? SortBy, bool Descending)
	{
		private const int DefaultPageSize = 10;
		private const int MaxPageSize = 100;
		private const int MaxKeywordLength = 100;

		public static ListQuery From(DataTableRequest? request)
		{
			var order = request?.Order?.FirstOrDefault();
			var sortBy = order != null && request!.Columns != null && order.Column >= 0 && order.Column < request.Columns.Count
				? request.Columns[order.Column].Data
				: null;

			var keyword = request?.Search?.Value?.Trim();
			if (keyword?.Length > MaxKeywordLength) keyword = keyword[..MaxKeywordLength];

			return new ListQuery(
				request?.Draw ?? 0,
				Math.Max(0, request?.Start ?? 0),
				request?.Length is > 0 ? Math.Min(request.Length, MaxPageSize) : DefaultPageSize,
				string.IsNullOrEmpty(keyword) ? null : keyword,
				sortBy,
				string.Equals(order?.Dir, "desc", StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>姓名用的關鍵字：拿掉空白，「王小明」「王 小明」都找得到</summary>
		public string? NameKeyword => Keyword?.Replace(" ", "");

		/// <summary>關鍵字是整數時當員編、會員編號比對</summary>
		public int? NumberKeyword => int.TryParse(Keyword, out var number) ? number : null;
	}

	public static class SortExtensions
	{
		/// <summary>依欄位排序。後面一定要再接 .ThenBy(主鍵)，值相同的資料翻頁才不會重複或漏掉</summary>
		public static IOrderedQueryable<T> Sort<T, TKey>(this IQueryable<T> query, Expression<Func<T, TKey>> key, bool descending)
			=> descending ? query.OrderByDescending(key) : query.OrderBy(key);
	}
}
