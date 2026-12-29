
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

		public PagedResult(IEnumerable<T> items, int total, int page, int pageSize)
		{
			Items = items.ToList();
			Total = total;
			Page = page;
			PageSize = pageSize;
		}

		public List<T> Items { get; set; } = [];
		public int Total { get; set; }
		public int Page { get; set; }
		public int PageSize { get; set; }
	}
}
