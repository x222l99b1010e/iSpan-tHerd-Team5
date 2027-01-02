using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging.Abstractions;
using System.Security.Claims;
using tHerdBackend.Admin.Infrastructure.Auth;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.USER;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.USER
{
	/// <summary>管理員給的密碼，員工要先換成自己的才能使用後台</summary>
	[Collection(DatabaseCollection.Name)]
	public class HandedPasswordTests(TestDatabase database)
	{
		private const string MyPassword = "My-own-pass-1";
		private const string AdminPassword = "Admin-set-pass-1";

		[Fact]
		public async Task 新員工要換成自己的密碼而且不能和原本一樣()
		{
			var (id, given) = await NewStaffAsync();
			Assert.True(await MustChangeAsync(id));

			await Assert.ThrowsAsync<UserFacingException>(() => ReplaceAsync(id, given));
			Assert.True(await MustChangeAsync(id));

			Assert.True(await ReplaceAsync(id, MyPassword));
			Assert.False(await MustChangeAsync(id));
			Assert.True(await IsPasswordAsync(id, MyPassword));
		}

		[Fact]
		public async Task 換過之後不能再不輸入舊密碼就改()
		{
			var id = await ReadyStaffAsync();

			Assert.False(await ReplaceAsync(id, "Another-pass-1"));

			Assert.True(await IsPasswordAsync(id, MyPassword));
		}

		[Fact]
		public async Task 管理員幫別人改密碼後對方要再換()
		{
			var (admin, staff) = (await ReadyStaffAsync(), await ReadyStaffAsync());

			await AsAsync(admin, scope => scope.Get<IStaffAdminService>().ChangePasswordAsync(staff, AdminPassword));

			Assert.True(await MustChangeAsync(staff));
		}

		[Fact]
		public async Task 在員工管理不能改自己的密碼或關閉自己的雙因素驗證()
		{
			var admin = await ReadyStaffAsync();
			await AsAsync(admin, async scope =>
			{
				var users = scope.Get<UserManager<ApplicationUser>>();
				await users.SetTwoFactorEnabledAsync((await users.FindByIdAsync(admin))!, true);
			});

			await Assert.ThrowsAsync<UserFacingException>(() => AsAsync(admin, scope => scope.Get<IStaffAdminService>().ChangePasswordAsync(admin, AdminPassword)));
			await Assert.ThrowsAsync<UserFacingException>(() => AsAsync(admin, scope => scope.Get<IStaffAdminService>().ResetTwoFactorAsync(admin)));

			Assert.True(await IsPasswordAsync(admin, MyPassword));
			await using var check = database.NewScope();
			Assert.True(check.Db.AspNetUsers.Single(u => u.Id == admin).TwoFactorEnabled);
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public async Task 用信裡的連結換過就不用再換(bool sameAsGiven)
		{
			var (id, given) = await NewStaffAsync();

			await AsAsync(id, async scope =>
			{
				var users = scope.Get<UserManager<ApplicationUser>>();
				var user = (await users.FindByIdAsync(id))!;
				var token = await users.GeneratePasswordResetTokenAsync(user);
				await scope.Get<OwnPassword>().ResetByLinkAsync(user, token, sameAsGiven ? given : MyPassword);
			});

			Assert.Equal(sameAsGiven, await MustChangeAsync(id));
		}

		[Fact]
		public async Task 在前台換過密碼也算()
		{
			var (id, given) = await NewStaffAsync();

			await AsAsync(id, async scope =>
			{
				var users = scope.Get<UserManager<ApplicationUser>>();
				await scope.Get<OwnPassword>().ChangeAsync((await users.FindByIdAsync(id))!, given, MyPassword);
			});

			Assert.False(await MustChangeAsync(id));
		}

		[Fact]
		public async Task 後台新增的會員不用換()
		{
			var form = NewAccount(new MemberEditDto());
			await AsAsync("", scope => scope.Get<IMemberAdminService>().CreateAsync(form));

			Assert.False(await MustChangeAsync(await FindIdAsync(form.Email!)));
		}

		[Fact]
		public void 換好之前其他頁面都導到設定新密碼()
		{
			var page = Assert.IsType<RedirectToPageResult>(Open("/ORD/Orders", marked: true));
			Assert.Equal("/Account/NewPassword", page.PageName);
			Assert.Equal("/ORD/Orders?page=2", page.RouteValues!["returnUrl"]);
			Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<JsonResult>(Open("/ORD/Orders", marked: true, isAjax: true)).StatusCode);

			Assert.Null(Open("/ORD/Orders", marked: false));
			Assert.Null(Open("/Identity/Account/NewPassword", marked: true, page: "/Account/NewPassword"));
			Assert.Null(Open("/Identity/Account/Logout", marked: true, page: "/Account/Logout", isPublic: true));
		}

		/// <summary>回傳 null 代表放行</summary>
		private static IActionResult? Open(string path, bool marked, bool isAjax = false, bool isPublic = false, string? page = null)
		{
			var claims = marked ? new[] { new Claim(HandedPassword.ClaimType, "1") } : [];
			var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")) };
			http.Request.Method = HttpMethods.Get;
			http.Request.Path = path;
			http.Request.QueryString = new QueryString("?page=2");
			http.Request.Headers.Accept = "text/html";
			if (isAjax) http.Request.Headers["X-Requested-With"] = "XMLHttpRequest";
			var action = new ActionDescriptor { EndpointMetadata = isPublic ? [new AllowAnonymousAttribute()] : [] };
			var context = new AuthorizationFilterContext(new ActionContext(http, new RouteData(new RouteValueDictionary { ["page"] = page }), action), []);

			new HandedPasswordFilter().OnAuthorization(context);
			return context.Result;
		}

		/// <summary>從後台新增一位員工，回傳帳號與系統產生的密碼</summary>
		private async Task<(string Id, string Password)> NewStaffAsync()
		{
			var password = "";
			var form = NewAccount(new StaffEditDto());
			await AsAsync("", async scope =>
			{
				form.RoleId = scope.Db.AspNetRoles.Single(r => r.Name == RoleNames.SuperAdmin).Id;
				password = await scope.Get<IStaffAdminService>().CreateAsync(form);
			});
			return (await FindIdAsync(form.Email!), password);
		}

		/// <summary>已經換成自己密碼的員工</summary>
		private async Task<string> ReadyStaffAsync()
		{
			var (id, _) = await NewStaffAsync();
			await ReplaceAsync(id, MyPassword);
			return id;
		}

		private static T NewAccount<T>(T form) where T : AccountEditDto
		{
			(form.LastName, form.FirstName, form.Email) = ("測試", "員工", $"staff{Guid.NewGuid():N}@example.com");
			return form;
		}

		private async Task<string> FindIdAsync(string email)
		{
			await using var scope = database.NewScope();
			return scope.Db.AspNetUsers.Single(u => u.Email == email).Id;
		}

		private async Task<bool> ReplaceAsync(string id, string password)
		{
			var replaced = false;
			await AsAsync(id, async scope => replaced = await scope.Get<IMyAccountService>().ReplaceHandedPasswordAsync(password));
			return replaced;
		}

		/// <summary>現在登入的話，會不會被要求換密碼</summary>
		private async Task<bool> MustChangeAsync(string id)
		{
			var must = false;
			await AsAsync(id, async scope =>
			{
				var user = (await scope.Get<UserManager<ApplicationUser>>().FindByIdAsync(id))!;
				must = HandedPassword.IsIn(await scope.Get<SignInManager<ApplicationUser>>().CreateUserPrincipalAsync(user));
			});
			return must;
		}

		private async Task<bool> IsPasswordAsync(string id, string password)
		{
			await using var scope = database.NewScope();
			var users = scope.Get<UserManager<ApplicationUser>>();
			return await users.CheckPasswordAsync((await users.FindByIdAsync(id))!, password);
		}

		/// <summary>用某個帳號的身分操作一次</summary>
		private async Task AsAsync(string id, Func<TestScope, Task> work)
		{
			await using var scope = database.NewScope();
			scope.Get<SignedInUser>().Id = id;
			scope.Get<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestServices = scope.Get<IServiceProvider>() };
			await work(scope);
		}
	}
}
