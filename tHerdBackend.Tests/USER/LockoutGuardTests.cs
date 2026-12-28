using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.USER;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.USER
{
	/// <summary>連續輸錯密碼或驗證碼會鎖住帳號</summary>
	[Collection(DatabaseCollection.Name)]
	public class LockoutGuardTests(TestDatabase database)
	{
		private const int MaxAttempts = 5;

		private readonly TestData _data = new(database);

		[Fact]
		public async Task 同時送很多次錯的密碼每次都算()
		{
			var member = await _data.MemberAsync(u => u.LockoutEnabled = true);
			var results = new AttemptResult[15];

			await Concurrently.RunAsync(database, results.Length, async (scope, i) => results[i] = await TryAsync(scope, member, isCorrect: false));

			Assert.Equal(MaxAttempts - 1, results.Count(r => r == AttemptResult.Wrong));
			Assert.Equal(results.Length - MaxAttempts + 1, results.Count(r => r == AttemptResult.LockedOut));
			await using var scope = database.NewScope();
			Assert.Equal(AttemptResult.LockedOut, await TryAsync(scope, member, isCorrect: true));
		}

		[Theory]
		[InlineData(true, 0)]
		[InlineData(false, 2)]
		public async Task 通過之後依設定歸零(bool resetOnPass, int expected)
		{
			var member = await _data.MemberAsync(u => u.LockoutEnabled = true);
			await using var scope = database.NewScope();
			for (var i = 0; i < 2; i++) await TryAsync(scope, member, isCorrect: false);

			Assert.Equal(AttemptResult.Passed, await TryAsync(scope, member, isCorrect: true, resetOnPass));

			Assert.Equal(expected, await scope.Db.AspNetUsers.Where(u => u.UserNumberId == member).Select(u => u.AccessFailedCount).SingleAsync());
		}

		private static async Task<AttemptResult> TryAsync(TestScope scope, int member, bool isCorrect, bool resetOnPass = true)
		{
			var users = scope.Get<UserManager<ApplicationUser>>();
			var user = await users.Users.SingleAsync(u => u.UserNumberId == member);
			var guard = new LockoutGuard(scope.Get<ApplicationDbContext>(), users, NullLogger<LockoutGuard>.Instance);
			return await guard.TryAsync(user, () => Task.FromResult(isCorrect), resetOnPass);
		}
	}
}
