using Microsoft.EntityFrameworkCore;

namespace tHerdBackend.Infra.DBSetting
{
	public static class DbContextExtensions
	{
		/// <summary>
		/// 整段在同一個交易裡做完，中途有例外就全部不算。
		/// 呼叫端已經開交易時沿用同一個，由最外層決定要不要提交
		/// </summary>
		public static async Task<T> InTransactionAsync<T>(this DbContext db, Func<Task<T>> work, CancellationToken ct = default)
		{
			if (db.Database.CurrentTransaction != null) return await work();

			await using var transaction = await db.Database.BeginTransactionAsync(ct);
			try
			{
				var result = await work();
				await transaction.CommitAsync(ct);
				return result;
			}
			catch
			{
				// 沒有寫進資料庫的修改不能留在 DbContext 裡，否則同一個請求後面的存檔會一起寫進去
				db.ChangeTracker.Clear();
				throw;
			}
		}
	}
}
