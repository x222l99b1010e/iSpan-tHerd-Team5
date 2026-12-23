
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace tHerdBackend.Core.DTOs.Common
{
	public static class Paging
	{
		/// <summary>頁碼太小或超過最後一頁時，改成最接近的那一頁</summary>
		public static int Clamp(int page, int total, int pageSize) => Math.Clamp(page, 1, Math.Max(1, (total + pageSize - 1) / pageSize));
	}

	/// <summary>一頁的資料與總筆數。頁碼從 1 起</summary>
	public class PagedResult<T>
	{
		public PagedResult() { }

		public PagedResult(IEnumerable<T> items, int totalCount, int pageIndex, int pageSize)
		{
			Items = items?.ToList() ?? new List<T>();
			TotalCount = totalCount;
			PageIndex = pageIndex;
			PageSize = pageSize;
		}

		public int TotalCount { get; set; }
		public int PageIndex { get; set; }
		public int PageSize { get; set; }
		public List<T> Items { get; set; } = new();

		/// <summary>前台讀的是 total 與 page，和上面兩個是同一個值</summary>
		[JsonPropertyName("total")]
		public int Total => TotalCount;

		[JsonPropertyName("page")]
		public int Page => PageIndex;
	}
}
