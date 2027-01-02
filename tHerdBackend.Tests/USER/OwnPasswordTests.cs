using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.USER;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.USER
{
	/// <summary>本人換自己的密碼，前台和後台共用</summary>
	[Collection(DatabaseCollection.Name)]
	public class OwnPasswordTests(TestDatabase database)
	{
		private const string OldPassword = "Old-pass-1";
		private const string NewPassword = "New-pass-1";

		private readonly TestData _data = new(database);

		[Fact]
		public async Task 換了密碼其他裝置都要重新登入()
		{
			var id = await MemberAsync();
			await IssueTokenAsync(id);

			await WithUserAsync(id, (own, user) => own.ChangeAsync(user, OldPassword, NewPassword));

			Assert.True(await IsPasswordAsync(id, NewPassword));
			Assert.True(await IsRevokedAsync(id));
		}

		[Fact]
		public async Task 目前的密碼輸錯會計入鎖定()
		{
			var id = await MemberAsync();
			for (var i = 0; i < 5; i++)
				await Assert.ThrowsAsync<UserFacingException>(() => WithUserAsync(id, (own, user) => own.ChangeAsync(user, "Wrong-pass-1", NewPassword)));

			await Assert.ThrowsAsync<UserFacingException>(() => WithUserAsync(id, (own, user) => own.ChangeAsync(user, OldPassword, NewPassword)));

			Assert.True(await IsPasswordAsync(id, OldPassword));
		}

		[Fact]
		public async Task 不能換成和目前一樣的密碼()
		{
			var id = await MemberAsync();

			var error = await Assert.ThrowsAsync<UserFacingException>(() => WithUserAsync(id, (own, user) => own.ChangeAsync(user, OldPassword, OldPassword)));

			Assert.Equal(nameof(MyPasswordDto.NewPassword), error.Field);
		}

		[Fact]
		public async Task 用信裡的連結重設後解除鎖定()
		{
			var id = await MemberAsync(u => (u.LockoutEnd, u.AccessFailedCount) = (DateTimeOffset.UtcNow.AddMinutes(10), 3));
			await IssueTokenAsync(id);

			await ResetByLinkAsync(id);

			await using var scope = database.NewScope();
			var saved = await scope.Db.AspNetUsers.AsNoTracking().SingleAsync(u => u.Id == id);
			Assert.Equal((null, 0, true), (saved.LockoutEnd, saved.AccessFailedCount, saved.EmailConfirmed));
			Assert.True(await IsPasswordAsync(id, NewPassword));
			Assert.True(await IsRevokedAsync(id));
		}

		[Fact]
		public async Task 停用的帳號不能用連結重設()
		{
			var id = await MemberAsync(u => u.IsActive = false);

			await Assert.ThrowsAsync<UserFacingException>(() => ResetByLinkAsync(id));

			Assert.True(await IsPasswordAsync(id, OldPassword));
		}

		[Fact]
		public async Task 帳號不存在和連結失效說的一樣()
		{
			var id = await MemberAsync();

			var missing = await Assert.ThrowsAsync<UserFacingException>(() => WithUserAsync(id, (own, _) => own.ResetByLinkAsync(null, "x", NewPassword)));
			var expired = await Assert.ThrowsAsync<UserFacingException>(() => WithUserAsync(id, (own, user) => own.ResetByLinkAsync(user, "x", NewPassword)));

			Assert.Equal(missing.Message, expired.Message);
		}

		private async Task ResetByLinkAsync(string id)
		{
			await using var scope = database.NewScope();
			var users = scope.Get<UserManager<ApplicationUser>>();
			var user = (await users.FindByIdAsync(id))!;
			await scope.Get<OwnPassword>().ResetByLinkAsync(user, await users.GeneratePasswordResetTokenAsync(user), NewPassword);
		}

		private async Task WithUserAsync(string id, Func<OwnPassword, ApplicationUser, Task> work)
		{
			await using var scope = database.NewScope();
			await work(scope.Get<OwnPassword>(), (await scope.Get<UserManager<ApplicationUser>>().FindByIdAsync(id))!);
		}

		private async Task IssueTokenAsync(string id)
		{
			await using var scope = database.NewScope();
			await scope.Get<IRefreshTokenService>().IssueAsync(id, "jwt", TimeSpan.FromDays(1));
		}

		private async Task<bool> IsRevokedAsync(string id)
		{
			await using var scope = database.NewScope();
			return (await scope.Get<ApplicationDbContext>().RefreshTokens.AsNoTracking().SingleAsync(t => t.UserId == id)).RevokedAtUtc != null;
		}

		private async Task<bool> IsPasswordAsync(string id, string password)
		{
			await using var scope = database.NewScope();
			var users = scope.Get<UserManager<ApplicationUser>>();
			return await users.CheckPasswordAsync((await users.FindByIdAsync(id))!, password);
		}

		private async Task<string> MemberAsync(Action<AspNetUser>? change = null)
		{
			var hash = new PasswordHasher<ApplicationUser>().HashPassword(null!, OldPassword);
			var number = await _data.MemberAsync(u =>
			{
				(u.PasswordHash, u.LockoutEnabled) = (hash, true);
				change?.Invoke(u);
			});
			await using var scope = database.NewScope();
			return await scope.Db.AspNetUsers.Where(u => u.UserNumberId == number).Select(u => u.Id).SingleAsync();
		}
	}
}
