using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Razor.Hosting;
using System.Reflection;
using System.Text.RegularExpressions;
using tHerdBackend.Admin.Infrastructure;
using tHerdBackend.USER.Rcl.Areas.USER.Controllers;

namespace tHerdBackend.Tests.USER
{
	public class ClosedIdentityPagesTests
	{
		/// <summary>專案沒有自己做的帳號頁會用套件內建的，每一頁都要確認過要不要開放</summary>
		[Fact]
		public void 套件內建的帳號頁不是自己做就是關閉()
		{
			var builtIn = Pages(typeof(IdentityBuilderUIExtensions).Assembly);
			var own = Pages(typeof(MeController).Assembly);

			var open = builtIn.Except(own, StringComparer.OrdinalIgnoreCase)
				.Except(ClosedIdentityPages.All.Select(p => p.Page), StringComparer.OrdinalIgnoreCase);

			Assert.Contains("/Account/Manage/ResetAuthenticator", builtIn);
			Assert.Empty(open);
		}

		private static List<string> Pages(Assembly assembly)
			=> new RazorCompiledItemLoader().LoadItems(assembly)
				.Where(item => item.Kind == "mvc.1.0.razor-page")
				// 套件的頁面分版本資料夾（V4、V5），路由上沒有這一層
				.Select(item => Regex.Replace(item.Identifier, @"^/Areas/Identity/Pages(/V\d+)?|\.cshtml$", ""))
				.Where(page => page.StartsWith("/Account/", StringComparison.Ordinal) && !page.Contains("/_"))
				.Distinct()
				.ToList();
	}
}
