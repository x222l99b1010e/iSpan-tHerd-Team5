using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.USER;
using tHerdBackend.Tests.Support;
using tHerdBackend.USER.Rcl.Services;

namespace tHerdBackend.Tests.USER
{
	/// <summary>後台員工的兩步驟驗證：用復原碼登入、換驗證器與換復原碼</summary>
	[Collection(DatabaseCollection.Name)]
	public class StaffTwoFactorTests(TestDatabase database)
	{
		private const string Password = "Staff-pass-1";
		private const string WrongCode = "AAAAA-BBBBB";

		[Fact]
		public async Task 復原碼用一次就失效()
		{
			var (id, codes) = await StaffAsync();

			Assert.Equal(SignInResult.Success, await SignInAsync(id, codes[0]));
			Assert.Equal(SignInResult.Failed, await SignInAsync(id, codes[0]));
		}

		[Fact]
		public async Task 復原碼連續輸錯會鎖住帳號()
		{
			var (id, codes) = await StaffAsync();
			for (var i = 0; i < 4; i++) Assert.Equal(SignInResult.Failed, await SignInAsync(id, WrongCode));
			Assert.Equal(SignInResult.LockedOut, await SignInAsync(id, WrongCode));

			Assert.Equal(SignInResult.LockedOut, await SignInAsync(id, codes[0], passwordFirst: false));
		}

		[Fact]
		public async Task 輸入密碼之後被停用就不能用復原碼登入()
		{
			var (id, codes) = await StaffAsync();

			var result = await SignInAsync(id, codes[0], beforeCode: () => ChangeAsync(id, u => u.IsActive = false));

			Assert.Equal(SignInResult.NotAllowed, result);
			await ChangeAsync(id, u => u.IsActive = true);
			Assert.Equal(SignInResult.Success, await SignInAsync(id, codes[0]));
		}

		[Fact]
		public async Task 換驗證器要輸入密碼而且換好之前先停用()
		{
			var (id, _) = await StaffAsync();

			await Assert.ThrowsAsync<UserFacingException>(() => WithUserAsync(id, (service, user) => service.RestartSetupAsync(user, "Wrong-pass-1", "測試")));
			Assert.Equal((true, 1), await StateAsync(id));

			await WithUserAsync(id, async (service, user) =>
			{
				var setup = await service.RestartSetupAsync(user, Password, "測試 後台");
				Assert.StartsWith("otpauth://totp/%E6%B8%AC%E8%A9%A6%20%E5%BE%8C%E5%8F%B0:", setup.AuthenticatorUri);
				return setup;
			});
			Assert.Equal((false, 0), await StateAsync(id));
		}

		[Fact]
		public async Task 換復原碼要輸入密碼而且舊的都失效()
		{
			var (id, codes) = await StaffAsync();

			await Assert.ThrowsAsync<UserFacingException>(() => WithUserAsync(id, (service, user) => service.RenewRecoveryCodesAsync(user, "Wrong-pass-1")));
			var renewed = await WithUserAsync(id, (service, user) => service.RenewRecoveryCodesAsync(user, Password));

			Assert.Equal(SignInResult.Failed, await SignInAsync(id, codes[0]));
			Assert.Equal(SignInResult.Success, await SignInAsync(id, renewed[0]));
		}

		/// <summary>先輸入密碼再輸入復原碼。兩步之間靠 cookie 記住是誰，跟瀏覽器一樣帶到下一個請求</summary>
		private async Task<SignInResult> SignInAsync(string id, string code, Func<Task>? beforeCode = null, bool passwordFirst = true)
		{
			// 帳號鎖住後密碼那一步就進不去，先解開輸入密碼、再鎖回去，才測得到復原碼這一步
			var lockoutEnd = await LockoutEndAsync(id);
			if (!passwordFirst) await ChangeAsync(id, u => u.LockoutEnd = null);
			var cookie = "";
			await WithSignInAsync(id, "", async (signIn, user, http) =>
			{
				Assert.True((await signIn.PasswordSignInAsync(user, Password, false, lockoutOnFailure: true)).RequiresTwoFactor);
				cookie = string.Join("; ", http.Response.Headers.SetCookie.Select(c => c!.Split(';')[0]));
			});
			if (!passwordFirst) await ChangeAsync(id, u => u.LockoutEnd = lockoutEnd);
			if (beforeCode != null) await beforeCode();

			var result = SignInResult.Failed;
			await WithSignInAsync(id, cookie, async (signIn, _, _) => result = await signIn.TwoFactorRecoveryCodeSignInAsync(code));
			return result;
		}

		private async Task WithSignInAsync(string id, string cookie, Func<StaffSignInManager, ApplicationUser, HttpContext, Task> work)
		{
			await using var scope = database.NewScope();
			var services = scope.Get<IServiceProvider>();
			var http = new DefaultHttpContext { RequestServices = services };
			http.Request.Scheme = "https";
			http.Request.Headers.Cookie = cookie;
			scope.Get<IHttpContextAccessor>().HttpContext = http;
			await work(ActivatorUtilities.CreateInstance<StaffSignInManager>(services), (await scope.Get<UserManager<ApplicationUser>>().FindByIdAsync(id))!, http);
		}

		private async Task<T> WithUserAsync<T>(string id, Func<TwoFactorService, ApplicationUser, Task<T>> work)
		{
			await using var scope = database.NewScope();
			return await work(scope.Get<TwoFactorService>(), (await scope.Get<UserManager<ApplicationUser>>().FindByIdAsync(id))!);
		}

		private async Task ChangeAsync(string id, Action<AspNetUser> change)
		{
			await using var scope = database.NewScope();
			change(await scope.Db.AspNetUsers.SingleAsync(u => u.Id == id));
			await scope.Db.SaveChangesAsync();
		}

		private async Task<DateTimeOffset?> LockoutEndAsync(string id)
		{
			await using var scope = database.NewScope();
			return await scope.Db.AspNetUsers.Where(u => u.Id == id).Select(u => u.LockoutEnd).SingleAsync();
		}

		private async Task<(bool IsEnabled, int FailedCount)> StateAsync(string id)
		{
			await using var scope = database.NewScope();
			var user = await scope.Db.AspNetUsers.AsNoTracking().SingleAsync(u => u.Id == id);
			return (user.TwoFactorEnabled, user.AccessFailedCount);
		}

		/// <summary>已經啟用兩步驟驗證的員工，回傳帳號與復原碼</summary>
		private async Task<(string Id, List<string> Codes)> StaffAsync()
		{
			await using var scope = database.NewScope();
			var users = scope.Get<UserManager<ApplicationUser>>();
			var email = $"staff{Guid.NewGuid():N}@example.com";
			var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, LastName = "測試", FirstName = "員工", Gender = "女", IsActive = true };
			Assert.True((await users.CreateAsync(user, Password)).Succeeded);
			Assert.True((await users.AddToRoleAsync(user, RoleNames.SuperAdmin)).Succeeded);
			Assert.True((await users.ResetAuthenticatorKeyAsync(user)).Succeeded);
			Assert.True((await users.SetTwoFactorEnabledAsync(user, true)).Succeeded);
			return (user.Id, (await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10))!.ToList());
		}
	}
}
