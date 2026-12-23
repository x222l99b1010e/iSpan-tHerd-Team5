using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using System.Security.Claims;
using tHerdBackend.Admin.Infrastructure.Auth;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Services.USER;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.USER
{
	/// <summary>後台員工能不能進某個模組的頁面</summary>
	[Collection(DatabaseCollection.Name)]
	public class ModuleAccessFilterTests(TestDatabase database)
	{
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
			{
				var id = scope.Db.AspNetRoles.Single(r => r.Name == role).Id;
				await scope.Get<IRoleAdminService>().SaveModulesAsync(new RoleModulesDto { RoleId = id, Modules = ["CS"] });
			}

			Assert.IsType<ForbidResult>(await OpenAsync("ORD", "Orders", "Index", role));
			Assert.Null(await OpenAsync("CS", "Tickets", "Index", role));
		}

		/// <summary>新增一個勾選了這些模組的角色，回傳角色名稱</summary>
		private async Task<string> RoleAsync(params string[] modules)
		{
			var role = SeedData.NewRole($"測試角色{Guid.NewGuid():N}");
			await using var scope = database.NewScope();
			scope.Db.AspNetRoles.Add(role);
			await scope.Db.SaveChangesAsync();
			await scope.Get<IRoleAdminService>().SaveModulesAsync(new RoleModulesDto { RoleId = role.Id, Modules = [.. modules] });
			return role.Name;
		}

		private Task<IActionResult?> OpenAsync(string area, string controller, string action, params string[] roles)
			=> OpenAsync(area, controller, action, http => http.Request.Headers.Accept = "text/html", roles);

		/// <summary>回傳 null 代表放行</summary>
		private async Task<IActionResult?> OpenAsync(string area, string controller, string action, Action<HttpContext> request, params string[] roles)
		{
			var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(roles.Select(r => new Claim(ClaimTypes.Role, r)), "Test")) };
			http.Request.Method = HttpMethods.Get;
			http.Request.Path = $"/{area}/{controller}/{action}";
			request(http);
			var route = new RouteData(new RouteValueDictionary { ["area"] = area, ["controller"] = controller, ["action"] = action });
			var context = new AuthorizationFilterContext(new ActionContext(http, route, new ActionDescriptor { EndpointMetadata = [] }), []);

			await using var scope = database.NewScope();
			await new ModuleAccessFilter(scope.Get<ModuleAccessService>()).OnAuthorizationAsync(context);
			return context.Result;
		}
	}
}
