using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Infra.Models;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.USER
{
	/// <summary>前台續期憑證：回應沒收到可以再換，被別人拿去用會全部登出</summary>
	[Collection(DatabaseCollection.Name)]
	public class RefreshTokenTests(TestDatabase database)
	{
		private static readonly TimeSpan Lifetime = TimeSpan.FromDays(1);

		private readonly TestData _data = new(database);

		[Fact]
		public async Task 新的憑證沒收到時過了半分鐘還能再換而且其他裝置不受影響()
		{
			var user = await MemberAsync();
			var (first, phone) = (await IssueAsync(user), await IssueAsync(user));
			await RotateAsync(first);
			await PassTimeAsync(user);

			var third = await RotateAsync(first);

			Assert.True(await IsValidAsync(third));
			Assert.True(await IsValidAsync(phone));
		}

		[Fact]
		public async Task 連續幾次都沒收到也能再換()
		{
			var user = await MemberAsync();
			var first = await IssueAsync(user);
			for (var i = 0; i < 3; i++)
			{
				await RotateAsync(first);
				await PassTimeAsync(user);
			}

			Assert.True(await IsValidAsync(await RotateAsync(first)));
		}

		[Fact]
		public async Task 換出來的已經用過時舊的再出現就全部登出()
		{
			var user = await MemberAsync();
			var (first, phone) = (await IssueAsync(user), await IssueAsync(user));
			var third = await RotateAsync(await RotateAsync(first));
			await PassTimeAsync(user);

			Assert.False(await IsValidAsync(first));

			Assert.False(await IsValidAsync(third));
			Assert.False(await IsValidAsync(phone));
		}

		[Fact]
		public async Task 別人拿舊的重換之後本人那張一出現就全部登出()
		{
			var user = await MemberAsync();
			var stolen = await IssueAsync(user);
			var mine = await RotateAsync(stolen);
			await PassTimeAsync(user);
			var thief = await RotateAsync(stolen);

			Assert.False(await IsValidAsync(mine));

			Assert.False(await IsValidAsync(thief));
		}

		[Fact]
		public async Task 兩個分頁同時續期兩張都能用()
		{
			var first = await IssueAsync(await MemberAsync());

			var (second, other) = (await RotateAsync(first), await RotateAsync(first));

			Assert.True(await IsValidAsync(second));
			Assert.True(await IsValidAsync(other));
		}

		[Fact]
		public async Task 續期途中登出時換出來的那張也不能用()
		{
			var user = await MemberAsync();
			var (first, phone) = (await IssueAsync(user), await IssueAsync(user));
			var second = await RotateAsync(first);

			await SignOutAsync(first);

			Assert.False(await IsValidAsync(first));
			Assert.False(await IsValidAsync(second));
			Assert.True(await IsValidAsync(phone));
		}

		[Fact]
		public async Task 登出與續期同時進行時不會留下能用的憑證()
		{
			for (var round = 0; round < 20; round++)
			{
				var user = await MemberAsync();
				var token = await IssueAsync(user);

				await Task.WhenAll(
					Task.Run(() => SignOutAsync(token)),
					Task.Run(async () =>
					{
						try
						{
							await RotateAsync(token);
						}
						catch (SecurityTokenException)
						{
							// 登出先完成
						}
					}));

				await using var scope = database.NewScope();
				Assert.False(await scope.Get<ApplicationDbContext>().RefreshTokens.AnyAsync(t => t.UserId == user && t.RevokedAtUtc == null));
			}
		}

		[Fact]
		public async Task 改密碼之後沒收到的那張不能再換也不影響新的登入()
		{
			var user = await MemberAsync();
			var first = await IssueAsync(user);
			await RotateAsync(first);
			await UseAsync(tokens => tokens.RevokeAllForUserAsync(user));
			var fresh = await IssueAsync(user);
			await PassTimeAsync(user);

			Assert.False(await IsValidAsync(first));

			Assert.True(await IsValidAsync(fresh));
		}

		private async Task<string> MemberAsync()
		{
			var number = await _data.MemberAsync();
			await using var scope = database.NewScope();
			return await scope.Db.AspNetUsers.Where(u => u.UserNumberId == number).Select(u => u.Id).SingleAsync();
		}

		private Task<string> IssueAsync(string user) => UseAsync(tokens => tokens.IssueAsync(user, "jti", Lifetime));

		private Task<string> RotateAsync(string token)
			=> UseAsync(async tokens => await tokens.RotateAsync(await tokens.ValidateAsync(token), "jti", Lifetime));

		private Task SignOutAsync(string token) => UseAsync(async tokens =>
		{
			await tokens.SignOutAsync(token);
			return true;
		});

		private Task<bool> IsValidAsync(string token) => UseAsync(async tokens =>
		{
			try
			{
				await tokens.ValidateAsync(token);
				return true;
			}
			catch (SecurityTokenException)
			{
				return false;
			}
		});

		private Task UseAsync(Func<IRefreshTokenService, Task> work) => UseAsync(async tokens =>
		{
			await work(tokens);
			return true;
		});

		private async Task<T> UseAsync<T>(Func<IRefreshTokenService, Task<T>> work)
		{
			await using var scope = database.NewScope();
			return await work(scope.Get<IRefreshTokenService>());
		}

		/// <summary>過了一分鐘</summary>
		private async Task PassTimeAsync(string user)
		{
			await using var scope = database.NewScope();
			await scope.Get<ApplicationDbContext>().RefreshTokens.Where(t => t.UserId == user && t.RevokedAtUtc != null)
				.ExecuteUpdateAsync(set => set.SetProperty(t => t.RevokedAtUtc, t => t.RevokedAtUtc!.Value.AddMinutes(-1)));
		}
	}
}
