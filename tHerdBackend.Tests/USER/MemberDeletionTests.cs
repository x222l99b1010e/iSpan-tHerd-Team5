using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.USER;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.USER
{
	/// <summary>會員刪除自己的帳戶：個人資料清掉、不能再登入，訂單留著</summary>
	[Collection(DatabaseCollection.Name)]
	public class MemberDeletionTests(TestDatabase database)
	{
		private const string Password = "Test-1234";

		private readonly TestData _data = new(database);

		[Fact]
		public async Task 刪除後個人資料清空而且所有裝置登出()
		{
			var member = await MemberAsync(u => (u.PhoneNumber, u.Address) = ("0912345678", "測試地址"));
			await using (var scope = database.NewScope())
			{
				await scope.Get<IRefreshTokenService>().IssueAsync(member.Id, "jwt", TimeSpan.FromDays(1));
				scope.Db.CsTickets.Add(new CsTicket { UserId = member.UserNumberId, Subject = "測試工單", Email = member.Email, CreatedDate = TaiwanTime.Now });
				await scope.Db.SaveChangesAsync();
			}

			await DeleteAsync(member, Password);

			await using var check = database.NewScope();
			var saved = await check.Db.AspNetUsers.AsNoTracking().SingleAsync(u => u.Id == member.Id);
			Assert.True(UserProfileRules.IsDeletedEmail(saved.Email));
			Assert.Equal((false, null, null, null), (saved.IsActive, saved.PasswordHash, saved.PhoneNumber, saved.Address));
			Assert.Equal("會員", UserProfileRules.MaskName(saved.LastName, saved.FirstName));
			Assert.NotNull((await check.Get<ApplicationDbContext>().RefreshTokens.SingleAsync(t => t.UserId == member.Id)).RevokedAtUtc);
			Assert.Null((await check.Db.CsTickets.SingleAsync(t => t.UserId == member.UserNumberId)).Email);
		}

		[Fact]
		public async Task 密碼不對就不刪除()
		{
			var member = await MemberAsync();

			await Assert.ThrowsAsync<UserFacingException>(() => DeleteAsync(member, "Wrong-1234"));

			await AssertKeptAsync(member);
		}

		[Fact]
		public async Task 已付款還沒完成的訂單要先結束()
		{
			var member = await MemberAsync();
			var sku = await _data.StockedSkuAsync();
			await _data.OrderAsync(member.UserNumberId, (sku.SkuId, 1), change: o => o.PaymentStatus = PaymentStatuses.Paid);

			await Assert.ThrowsAsync<UserFacingException>(() => DeleteAsync(member, Password));

			await AssertKeptAsync(member);
		}

		[Fact]
		public async Task 還沒付款的訂單不擋刪除而且訂單留著()
		{
			var member = await MemberAsync();
			var sku = await _data.StockedSkuAsync();
			await _data.OrderAsync(member.UserNumberId, (sku.SkuId, 1));

			await DeleteAsync(member, Password);

			Assert.Equal(1, await _data.OrderCountAsync(member.UserNumberId));
		}

		[Fact]
		public async Task 刪除帳戶的會員後台只能查看不能修改()
		{
			var member = await MemberAsync();
			await DeleteAsync(member, Password);

			await using var scope = database.NewScope();
			var members = scope.Get<IMemberAdminService>();
			Assert.NotNull(await members.GetFormAsync(member.Id));
			await Assert.ThrowsAsync<UserFacingException>(() => members.SetActiveAsync(member.Id, true));
			await Assert.ThrowsAsync<UserFacingException>(() => members.ResetPasswordAsync(member.Id));
			await Assert.ThrowsAsync<UserFacingException>(() => members.UpdateFieldAsync(member.Id, "LastName", "王"));
		}

		private async Task AssertKeptAsync(AspNetUser member)
		{
			await using var scope = database.NewScope();
			var saved = await scope.Db.AspNetUsers.AsNoTracking().SingleAsync(u => u.Id == member.Id);
			Assert.Equal((true, member.Email), (saved.IsActive, saved.Email));
		}

		private async Task DeleteAsync(AspNetUser member, string password)
		{
			await using var scope = database.NewScope();
			var user = await scope.Get<UserManager<ApplicationUser>>().FindByIdAsync(member.Id);
			await scope.Get<MemberDeletionService>().DeleteAsync(user!, new DeleteAccountDto { Password = password });
		}

		private async Task<AspNetUser> MemberAsync(Action<AspNetUser>? change = null)
		{
			var hash = new PasswordHasher<ApplicationUser>().HashPassword(null!, Password);
			var number = await _data.MemberAsync(u =>
			{
				u.PasswordHash = hash;
				change?.Invoke(u);
			});
			await using var scope = database.NewScope();
			return await scope.Db.AspNetUsers.AsNoTracking().SingleAsync(u => u.UserNumberId == number);
		}
	}
}
