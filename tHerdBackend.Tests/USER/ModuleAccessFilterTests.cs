using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using System.Reflection;
using tHerdBackend.Admin.Infrastructure.Auth;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Services.USER;
using tHerdBackend.Tests.Support;
using tHerdBackend.UIKit.Rcl.Infrastructure;
using tHerdBackend.USER.Rcl.Areas.USER.Controllers;

namespace tHerdBackend.Tests.USER
{
	/// <summary>後台員工能不能進某個模組的頁面</summary>
	[Collection(DatabaseCollection.Name)]
	public class ModuleAccessFilterTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Fact]
		public async Task 只能進角色有勾選的模組()
		{
			var role = await RoleAsync("ORD", "SUP");

			Assert.Null(await OpenAsync("ORD", "Orders", "Index", role));
			Assert.Null(await OpenAsync("SUP", "Stocks", "Index", role));
			foreach (var area in SeedData.Modules.Except(["ORD", "SUP"]))
				Assert.IsType<ForbidResult>(await OpenAsync(area, "Any", "Index", role));
		}

		[Fact]
		public async Task 有多個角色時模組合併計算()
		{
			var orders = await RoleAsync("ORD");
			var content = await RoleAsync("CNT");

			Assert.Null(await OpenAsync("ORD", "Orders", "Index", orders, content));
			Assert.Null(await OpenAsync("CNT", "Pages", "Index", orders, content));
			Assert.IsType<ForbidResult>(await OpenAsync("MKT", "Coupons", "Index", orders, content));
		}

		[Fact]
		public async Task 超級管理員可以進所有模組()
		{
			foreach (var area in SeedData.Modules)
				Assert.Null(await OpenAsync(area, "Any", "Index", RoleNames.SuperAdmin));
		}

		[Fact]
		public async Task 沒有勾選模組的角色只能進自己的個人資料()
		{
			var role = await RoleAsync();

			Assert.Null(await OpenAsync("USER", "Me", "Index", role));
			Assert.IsType<ForbidResult>(await OpenAsync("USER", "Staff", "Index", role));
			Assert.IsType<ForbidResult>(await OpenAsync("SYS", "Images", "Pick", role));
		}

		[Fact]
		public async Task 各模組共用的圖片功能有任一模組就能用()
		{
			var role = await RoleAsync("PROD");

			foreach (var action in new[] { "Pick", "Upload", "Form", "Save" })
				Assert.Null(await OpenAsync("SYS", "Images", action, role));
			Assert.IsType<ForbidResult>(await OpenAsync("SYS", "Images", "Delete", role));
		}

		[Fact]
		public async Task 不是開頁面的請求回傳403與說明()
		{
			var role = await RoleAsync("PROD");

			var ajax = await OpenAsync("ORD", "Orders", "List", http => http.Request.Headers["X-Requested-With"] = "XMLHttpRequest", role);
			var write = await OpenAsync("ORD", "Orders", "ChangeStatus", http => http.Request.Method = HttpMethods.Post, role);

			Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<JsonResult>(ajax).StatusCode);
			Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<JsonResult>(write).StatusCode);
		}

		[Fact]
		public async Task 取消勾選模組後立刻不能進()
		{
			var role = await RoleAsync("ORD");
			Assert.Null(await OpenAsync("ORD", "Orders", "Index", role));

			await using (var scope = database.NewScope())
				await _data.SetModulesAsync(scope.Db.AspNetRoles.Single(r => r.Name == role).Id, "CS");

			Assert.IsType<ForbidResult>(await OpenAsync("ORD", "Orders", "Index", role));
			Assert.Null(await OpenAsync("CS", "Tickets", "Index", role));
		}

		[Fact]
		public async Task 沒有客服權限時首頁導到選單上第一個打得開的頁面()
		{
			var role = await RoleAsync("USER");

			var landing = Assert.IsType<LocalRedirectResult>(await OpenAsync("CS", "Dashboard", "Index", HomePage, role));
			Assert.Equal("/USER/Members/Index", landing.Url);
			Assert.IsType<ForbidResult>(await OpenAsync("CS", "Dashboard", "Index", HomePage, await RoleAsync("MKT")));

			static void HomePage(HttpContext http)
			{
				http.Request.Headers.Accept = "text/html";
				http.Request.Path = "/";
			}
		}

		private Task<string> RoleAsync(params string[] modules) => _data.RoleAsync(modules);

		private Task<IActionResult?> OpenAsync(string area, string controller, string action, params string[] roles)
			=> OpenAsync(area, controller, action, http => http.Request.Headers.Accept = "text/html", roles);

		/// <summary>回傳 null 代表放行</summary>
		private async Task<IActionResult?> OpenAsync(string area, string controller, string action, Action<HttpContext> request, params string[] roles)
		{
			var http = new DefaultHttpContext { User = TestData.StaffWith(roles) };
			http.Request.Method = HttpMethods.Get;
			http.Request.Path = $"/{area}/{controller}/{action}";
			request(http);
			var route = new RouteData(new RouteValueDictionary { ["area"] = area, ["controller"] = controller, ["action"] = action });
			var context = new AuthorizationFilterContext(new ActionContext(http, route, new ActionDescriptor { EndpointMetadata = [] }), []);

			await using var scope = database.NewScope();
			var access = scope.Get<ModuleAccessService>();
			await new ModuleAccessFilter(access, new StaffMenu(new Menu(), access, new Menu())).OnAuthorizationAsync(context);
			return context.Result;
		}

		/// <summary>「會員 / 權限」的選單，順序和正式資料一樣：前兩頁只有超級管理員能進</summary>
		private sealed class Menu : ISysProgramConfigRepository, IActionDescriptorCollectionProvider
		{
			private static readonly Type[] Pages = [typeof(UserPermissionsController), typeof(AdminsController), typeof(MembersController)];

			public Task<IReadOnlyList<MenuModuleDto>> GetSidebarAsync() => Task.FromResult<IReadOnlyList<MenuModuleDto>>(
				[new() { ModuleId = "USER", Items = [.. Pages.Select((page, i) => new MenuItemDto { Area = "USER", Controller = NameOf(page), ActionName = "Index", OrderSeq = i })] }]);

			public ActionDescriptorCollection ActionDescriptors => new(
				[.. Pages.Select(page => new ControllerActionDescriptor
				{
					ControllerName = NameOf(page),
					ControllerTypeInfo = page.GetTypeInfo(),
					RouteValues = new Dictionary<string, string?> { ["area"] = "USER" }
				})], 1);

			private static string NameOf(Type page) => page.Name.Replace("Controller", "");
		}
	}
}
