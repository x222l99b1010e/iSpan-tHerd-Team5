using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.USER
{
	public static class AccountTurn
	{
		/// <summary>
		/// 同一個帳號的操作排隊，輪到時先重讀帳號。同時送很多次密碼時，每一次都要看到前一次記下的錯誤次數，不然只會算一次
		/// </summary>
		public static Task<T> InTurnAsync<T>(this ApplicationDbContext app, ApplicationUser user, Func<Task<T>> work)
			=> app.InTransactionAsync(async () =>
			{
				await app.Database.ExecuteSqlAsync($"SELECT 1 FROM AspNetUsers WITH (UPDLOCK) WHERE Id = {user.Id}");
				await app.Entry(user).ReloadAsync();
				return await work();
			});
	}
}
