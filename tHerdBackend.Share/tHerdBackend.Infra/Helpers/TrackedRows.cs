using Microsoft.EntityFrameworkCore;

namespace tHerdBackend.Infra.Helpers
{
	public static class TrackedRows
	{
		/// <summary>
		/// 讓 DbContext 已經在追蹤的資料換成資料庫現在的值，一次查回。鎖住資料之後呼叫：
		/// EF 再查一次也不會更新追蹤中的資料，照舊值加減就會蓋掉別人的修改
		/// </summary>
		/// <param name="rows">資料庫裡的這些資料</param>
		/// <param name="isMine">追蹤中的資料哪些要更新，條件和 rows 相同。還沒存進資料庫的不動</param>
		public static async Task RefreshTrackedAsync<T>(this IQueryable<T> rows, DbContext db, Func<T, int> key, Func<T, bool> isMine, CancellationToken ct = default) where T : class
		{
			var tracked = db.ChangeTracker.Entries<T>().Where(e => e.State != EntityState.Added && isMine(e.Entity)).ToList();
			if (tracked.Count == 0) return;

			var saved = await rows.AsNoTracking().ToDictionaryAsync(key, ct);
			foreach (var entry in tracked)
			{
				if (!saved.TryGetValue(key(entry.Entity), out var row))
				{
					entry.State = EntityState.Detached;
					continue;
				}
				entry.OriginalValues.SetValues(row);
				entry.CurrentValues.SetValues(row);
				entry.State = EntityState.Unchanged;
			}
		}
	}
}
