using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Exceptions;

namespace tHerdBackend.Tests.Support
{
	/// <summary>模擬好幾個人同時操作</summary>
	public static class Concurrently
	{
		/// <summary>
		/// 同時執行 count 次，每次用自己的 scope。回傳成功幾次；
		/// 被業務規則擋下的（UserFacingException）算失敗，其他例外代表程式有問題，直接丟出來
		/// </summary>
		public static async Task<int> RunAsync(TestDatabase database, int count, Func<TestScope, int, Task> work)
		{
			var results = await Task.WhenAll(Enumerable.Range(0, count).Select(i => Task.Run(async () =>
			{
				await using var scope = database.NewScope();
				try
				{
					await work(scope, i);
					return true;
				}
				catch (UserFacingException)
				{
					return false;
				}
			})));
			return results.Count(succeeded => succeeded);
		}

		/// <summary>執行這句 SQL 並鎖住碰到的資料，讓別的操作停在這裡；釋放時復原</summary>
		public static async Task<TestScope> LockAsync(TestDatabase database, string sql)
		{
			var scope = database.NewScope();
			await scope.Db.Database.BeginTransactionAsync();
			await scope.Db.Database.ExecuteSqlRawAsync(sql);
			return scope;
		}

		/// <summary>等到剛好有 count 個連線在等別人放開資料</summary>
		public static async Task WaitForBlockedAsync(TestDatabase database, int count)
		{
			await using var scope = database.NewScope();
			for (var i = 0; i < 100; i++)
			{
				await Task.Delay(50);
				if (await scope.Db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sys.dm_exec_requests WHERE database_id = DB_ID() AND blocking_session_id <> 0").SingleAsync() == count) return;
			}
			Assert.Fail($"沒有等到 {count} 個連線互相等待");
		}
	}
}
