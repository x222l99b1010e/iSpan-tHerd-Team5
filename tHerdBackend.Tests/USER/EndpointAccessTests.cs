using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using System.Reflection;
using tHerdBackend.SharedApi.Controllers.Common;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.USER
{
	/// <summary>
	/// 新增端點時忘了限制登入，這裡會失敗。真的要開放給沒登入的人用，才加進清單
	/// </summary>
	public class EndpointAccessTests
	{
		/// <summary>前台 API 不用登入就能呼叫的端點</summary>
		private static readonly string[] PublicApi =
		[
			// 註冊、登入。DevToken 只在本機開發有作用
			"Account/ConfirmEmail", "Account/Forgot", "Account/Register", "Account/ResendConfirm", "Account/ResetPassword",
			"Auth/ExchangeExternal", "Auth/ExternalLogin", "Auth/ExternalLoginCallback", "Auth/Guest", "Auth/Login", "Auth/LoginTwoFactor",
			"Auth/Logout", "Auth/Refresh", "DevAuth/DevToken",
			// 商品、品牌、廣告、配送方式
			"Products/AddToCart", "Products/GetAttributes", "Products/GetBrands", "Products/GetCartCount", "Products/GetCategory",
			"Products/GetDetail", "Products/GetReactions", "Products/Search",
			"Brands/GetFeatured", "Brands/GetGroups", "Brands/GetPage", "Brands/GetTopSelling",
			"Ad/List", "Ad/MailLatest", "Logistics/Get", "Logistics/GetMapForm",
			// 文章與營養資料
			"Articles/Find", "Articles/GetCategories", "Articles/Search", "Tags/GetProducts", "Tags/GetTag",
			"Nutrition/Compare", "Nutrition/Find", "Nutrition/GetAnalytes", "Nutrition/GetCategories", "Nutrition/Search",
			// 常見問題與客服工單
			"Faqs/AddFeedback", "Faqs/Ask", "Faqs/GetAll", "Faqs/Search", "Tickets/Create", "Tickets/GetCategories",
			// 綠界與 LINE Pay 呼叫或導回的網址
			"ArticlePurchases/Cancel", "ArticlePurchases/Confirm", "Logistics/OnMapReply", "Payment/Notify"
		];

		/// <summary>後台不用登入就能開的頁面</summary>
		private static readonly string[] PublicAdmin = ["Home/Error"];

		/// <summary>後台不屬於任何模組、登入的員工都能開的頁面</summary>
		private static readonly string[] AdminWithoutModule = ["Home/Error"];

		[Fact]
		public void 前台API沒有列在清單上的端點都要登入()
		{
			var open = ActionsOf(typeof(SharedApi.Program).Assembly).Where(a => IsAnonymous(a) || !a.EndpointMetadata.OfType<IAuthorizeData>().Any());

			Assert.Equal(PublicApi.Order(), Names(open));
		}

		[Fact]
		public void 後台沒有列在清單上的頁面都要登入()
			=> Assert.Equal(PublicAdmin, Names(AdminActions().Where(IsAnonymous)));

		[Fact]
		public void 後台的頁面都屬於權限有管到的模組()
		{
			var actions = AdminActions();

			// 沒有 Area 或 Area 名稱打錯時，模組權限不會檢查
			Assert.Equal(AdminWithoutModule, Names(actions.Where(a => !SeedData.Modules.Contains(AreaOf(a)))));
			Assert.Equal(SeedData.Modules, actions.Select(AreaOf).OfType<string>().Distinct().Order());
		}

		[Fact]
		public async Task 開發用的自動登入在正式環境沒有作用()
		{
			var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["DevAuth:Enabled"] = "true" }).Build();
			var controller = new DevAuthController(new ProductionEnvironment(), config, null!, null!);

			Assert.IsType<NotFoundResult>(await controller.DevToken());
		}

		private static bool IsAnonymous(ControllerActionDescriptor action) => action.EndpointMetadata.OfType<IAllowAnonymous>().Any();

		private static string? AreaOf(ControllerActionDescriptor action) => action.RouteValues.TryGetValue("area", out var area) ? area : null;

		private static IEnumerable<string> Names(IEnumerable<ControllerActionDescriptor> actions)
			=> actions.Select(a => $"{a.ControllerName}/{a.ActionName}").Distinct().Order();

		/// <summary>後台網站與各模組的頁面。各模組由建置時寫在組件上的清單取得，和網站啟動時相同</summary>
		private static List<ControllerActionDescriptor> AdminActions()
		{
			var admin = typeof(Admin.Program).Assembly;
			var modules = admin.GetCustomAttributes<ApplicationPartAttribute>().Select(part => Assembly.Load(part.AssemblyName));
			return ActionsOf([admin, .. modules]);
		}

		private static List<ControllerActionDescriptor> ActionsOf(params Assembly[] assemblies)
		{
			var services = new ServiceCollection();
			services.AddLogging();
			var mvc = services.AddControllers();
			foreach (var assembly in assemblies) mvc.AddApplicationPart(assembly);
			using var provider = services.BuildServiceProvider();
			return provider.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items.OfType<ControllerActionDescriptor>().ToList();
		}

		private sealed class ProductionEnvironment : IWebHostEnvironment
		{
			public string EnvironmentName { get; set; } = "Production";
			public string ApplicationName { get; set; } = "";
			public string WebRootPath { get; set; } = "";
			public string ContentRootPath { get; set; } = "";
			public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
			public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
		}
	}
}
