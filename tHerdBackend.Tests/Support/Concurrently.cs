using tHerdBackend.Core.Exceptions;

namespace tHerdBackend.Tests.Support
{
	/// <summary>模擬好幾個人同時按下同一個按鈕</summary>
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
	}
}
