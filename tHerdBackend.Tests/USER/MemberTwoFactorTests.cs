using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Infra.Models;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.USER
{
	/// <summary>後台替手機和復原碼都遺失的會員關閉兩步驟驗證</summary>
	[Collection(DatabaseCollection.Name)]
	public class MemberTwoFactorTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Fact]
		public async Task 關閉後解除鎖定並登出所有裝置()
		{
			var member = await MemberAsync(u => (u.LockoutEnabled, u.LockoutEnd, u.AccessFailedCount) = (true, DateTimeOffset.UtcNow.AddMinutes(10), 3));
			await using (var scope = database.NewScope())
				await scope.Get<IRefreshTokenService>().IssueAsync(member.Id, "jwt", TimeSpan.FromDays(1));

			await CloseAsync(member, "手機遺失");

			await using var check = database.NewScope();
			var saved = await check.Get<UserManager<ApplicationUser>>().FindByIdAsync(member.Id);
			Assert.Equal((false, null, 0), (saved!.TwoFactorEnabled, saved.LockoutEnd, saved.AccessFailedCount));
			Assert.NotEqual(member.SecurityStamp, saved.SecurityStamp);
			Assert.NotNull((await check.Get<ApplicationDbContext>().RefreshTokens.SingleAsync(t => t.UserId == member.Id)).RevokedAtUtc);
		}

		[Fact]
		public async Task 關閉後留下原因並通知會員但不透露原因()
		{
			var member = await MemberAsync();

			await CloseAsync(member, " 手機遺失，已核對訂單 ");

			await using var scope = database.NewScope();
			var form = await scope.Get<IMemberAdminService>().GetFormAsync(member.Id);
			Assert.False(form!.TwoFactorEnabled);
			var reset = Assert.Single(form.TwoFactorResets);
			Assert.Equal("手機遺失，已核對訂單", reset.Reason);
			Assert.Contains(TestData.StaffId.ToString(), reset.By);
			var mail = Assert.Single(scope.Get<SentMails>().To(member.Email!));
			Assert.Contains("兩步驟驗證", mail.Subject);
			Assert.DoesNotContain("已核對訂單", mail.Body);
		}

		[Theory]
		[InlineData(null)]
		[InlineData("  ")]
		public async Task 沒寫原因不能關閉(string? reason)
		{
			var member = await MemberAsync();

			await Assert.ThrowsAsync<UserFacingException>(() => CloseAsync(member, reason));

			await AssertUnchangedAsync(member);
		}

		[Fact]
		public async Task 原因太長不能關閉()
		{
			var member = await MemberAsync();

			await Assert.ThrowsAsync<UserFacingException>(() => CloseAsync(member, new string('字', MemberEditDto.MaxTwoFactorReasonLength + 1)));

			await AssertUnchangedAsync(member);
		}

		[Fact]
		public async Task 沒有啟用的會員不會留下紀錄()
		{
			var member = await MemberAsync(u => u.TwoFactorEnabled = false);

			await Assert.ThrowsAsync<UserFacingException>(() => CloseAsync(member, "手機遺失"));

			await using var scope = database.NewScope();
			Assert.False(await scope.Db.UserTwoFactorResetHistories.AnyAsync(h => h.UserNumberId == member.UserNumberId));
			Assert.Empty(scope.Get<SentMails>().To(member.Email!));
		}

		private async Task AssertUnchangedAsync(AspNetUser member)
		{
			await using var scope = database.NewScope();
			Assert.True(await scope.Db.AspNetUsers.Where(u => u.Id == member.Id).Select(u => u.TwoFactorEnabled).SingleAsync());
			Assert.False(await scope.Db.UserTwoFactorResetHistories.AnyAsync(h => h.UserNumberId == member.UserNumberId));
			Assert.Empty(scope.Get<SentMails>().To(member.Email!));
		}

		private async Task CloseAsync(AspNetUser member, string? reason)
		{
			await using var scope = database.NewScope();
			scope.Get<SignedInUser>().UserNumberId = TestData.StaffId;
			await scope.Get<IMemberAdminService>().CloseTwoFactorAsync(member.Id, reason);
		}

		/// <summary>已經啟用兩步驟驗證的會員</summary>
		private async Task<AspNetUser> MemberAsync(Action<AspNetUser>? change = null)
		{
			var number = await _data.MemberAsync(user =>
			{
				user.TwoFactorEnabled = true;
				change?.Invoke(user);
			});
			await using var scope = database.NewScope();
			return await scope.Db.AspNetUsers.AsNoTracking().SingleAsync(u => u.UserNumberId == number);
		}
	}
}
