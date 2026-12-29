using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using tHerdBackend.Infra.DBSetting;

namespace tHerdBackend.Infra.Helpers
{
	/// <summary>Dapper 與 EF 共用連線</summary>
	public static class DbConnectionHelper
	{
		/// <summary>
		/// 已經打開的連線。DbContext 有交易時用同一個連線與交易，沒有時開一個新的；
		/// shouldDispose 是 true 時由呼叫端釋放
		/// </summary>
		public static async Task<(DbConnection conn, DbTransaction? tx, bool shouldDispose)> GetConnectionAsync(DbContext db, ISqlConnectionFactory factory, CancellationToken ct = default)
		{
			if (db.Database.CurrentTransaction is { } transaction)
				return (db.Database.GetDbConnection(), transaction.GetDbTransaction(), false);

			var conn = factory.Create();
			try
			{
				await conn.OpenAsync(ct);
				return (conn, null, true);
			}
			catch
			{
				await conn.DisposeAsync();
				throw;
			}
		}
	}
}
