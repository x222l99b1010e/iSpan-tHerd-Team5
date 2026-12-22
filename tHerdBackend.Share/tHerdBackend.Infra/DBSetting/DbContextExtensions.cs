using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace tHerdBackend.Infra.DBSetting
{
	public static class DbContextExtensions
	{
		/// <summary>
		/// 整段在同一個交易裡做完，中途有例外就全部不算。
		/// 呼叫端已經開交易時沿用同一個，由最外層決定要不要提交
		/// </summary>
		public static async Task<T> InTransactionAsync<T>(this DbContext db, Func<Task<T>> work, CancellationToken ct = default,
			IsolationLevel isolation = IsolationLevel.Unspecified)
		{
			if (db.Database.CurrentTransaction != null) return await work();

			await using var transaction = await db.Database.BeginTransactionAsync(isolation, ct);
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

		/// <summary>
		/// 兩個 DbContext 連同一個資料庫時（帳號在 ApplicationDbContext、業務資料在 tHerdDBContext），
		/// 用同一個連線與交易，要嘛一起成功、要嘛都不算
		/// </summary>
		public static async Task<T> InTransactionAsync<T>(this DbContext db, DbContext other, Func<Task<T>> work, CancellationToken ct = default)
		{
			try
			{
				return await db.InTransactionAsync(async () =>
				{
					other.Database.SetDbConnection(db.Database.GetDbConnection());
					await other.Database.UseTransactionAsync(db.Database.CurrentTransaction!.GetDbTransaction(), ct);
					return await work();
				}, ct);
			}
			catch
			{
				other.ChangeTracker.Clear();
				throw;
			}
			finally
			{
				await other.Database.UseTransactionAsync(null, CancellationToken.None);
			}
		}
	}
}
