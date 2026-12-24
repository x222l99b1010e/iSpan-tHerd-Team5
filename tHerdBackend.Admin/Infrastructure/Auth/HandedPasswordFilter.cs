using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using tHerdBackend.Services.USER;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.Admin.Infrastructure.Auth
{
	/// <summary>密碼還是管理員給的那一組時，只能開「設定新密碼」頁與不用登入的頁面（登入、登出等）</summary>
	public sealed class HandedPasswordFilter : IAuthorizationFilter
	{
		private const string NewPasswordPage = "/Account/NewPassword";

		public void OnAuthorization(AuthorizationFilterContext context)
		{
			if (!HandedPassword.IsIn(context.HttpContext.User)) return;
			if (context.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any()) return;
			if (context.RouteData.Values["page"] as string == NewPasswordPage) return;

			var request = context.HttpContext.Request;
			context.Result = request.IsPage()
				? new RedirectToPageResult(NewPasswordPage, new { area = "Identity", returnUrl = $"{request.PathBase}{request.Path}{request.QueryString}" })
				: AdminResults.Refused("請先設定新密碼，再使用後台");
		}
	}
}
