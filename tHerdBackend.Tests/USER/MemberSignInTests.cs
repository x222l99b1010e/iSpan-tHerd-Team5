using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.USER;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.USER
{
	/// <summary>登入代碼只能用一次，以及帳號相關的信寄給誰、寫什麼</summary>
	[Collection(DatabaseCollection.Name)]
	public class MemberSignInTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Fact]
		public async Task 同一個代碼同時送來兩次只有一次能登入()
		{
			var member = await MemberAsync();
			await using var scope = database.NewScope();
			var code = await scope.Get<OneTimeTickets>().CreateAsync(OneTimeTickets.External, new(member.Id, false));

			var results = await Task.WhenAll(RedeemAsync(code), RedeemAsync(code));

			Assert.Single(results, passed => passed);
		}

		[Fact]
		public async Task 停用的帳號申請重設密碼時收到停用通知()
		{
			var member = await MemberAsync(u => u.IsActive = false);
			await using var scope = database.NewScope();

			await scope.Get<MemberAccountService>().ForgotPasswordAsync(member.Email);

			var mail = Assert.Single(scope.Get<SentMails>().To(member.Email!));
			Assert.Contains("已經停用", mail.Subject);
			Assert.DoesNotContain("reset-password", mail.Body);
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public async Task 信箱驗證過才在信裡寫姓名(bool confirmed)
		{
			var member = await MemberAsync(u => (u.EmailConfirmed, u.FirstName) = (confirmed, "廣告文字"));
			await using var scope = database.NewScope();

			await scope.Get<MemberAccountService>().ForgotPasswordAsync(member.Email);

			var mail = Assert.Single(scope.Get<SentMails>().To(member.Email!));
			Assert.Equal(confirmed, System.Net.WebUtility.HtmlDecode(mail.Body).Contains("廣告文字"));
		}

		[Fact]
		public async Task 用信件連結改密碼後舊密碼不能用而且所有裝置登出()
		{
			var member = await MemberAsync();
			await using var scope = database.NewScope();
			var users = scope.Get<UserManager<ApplicationUser>>();
			var user = (await users.FindByIdAsync(member.Id))!;
			await scope.Get<Core.Abstractions.Security.IRefreshTokenService>().IssueAsync(member.Id, "jwt", TimeSpan.FromDays(1));
			var token = Microsoft.AspNetCore.WebUtilities.WebEncoders.Base64UrlEncode(System.Text.Encoding.UTF8.GetBytes(await users.GeneratePasswordResetTokenAsync(user)));

			await scope.Get<MemberAccountService>().ResetPasswordAsync(new ResetPasswordDto { UserId = member.Id, Token = token, NewPassword = "Changed-1234" });

			Assert.True(await users.CheckPasswordAsync(user, "Changed-1234"));
			Assert.False(await scope.Get<ApplicationDbContext>().RefreshTokens.AnyAsync(t => t.UserId == member.Id && t.RevokedAtUtc == null));
		}

		private async Task<bool> RedeemAsync(string code)
		{
			await using var scope = database.NewScope();
			try
			{
				await scope.Get<MemberSignInService>().RedeemExternalAsync(code);
				return true;
			}
			catch (UserFacingException)
			{
				return false;
			}
		}

		private async Task<AspNetUser> MemberAsync(Action<AspNetUser>? change = null)
		{
			// 帳號服務用轉成大寫的信箱找人
			var number = await _data.MemberAsync(u =>
			{
				u.NormalizedEmail = u.NormalizedUserName = u.Email!.ToUpperInvariant();
				u.EmailConfirmed = true;
				change?.Invoke(u);
			});
			await using var scope = database.NewScope();
			return await scope.Db.AspNetUsers.AsNoTracking().SingleAsync(u => u.UserNumberId == number);
		}
	}
}
