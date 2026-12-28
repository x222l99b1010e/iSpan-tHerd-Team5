using Microsoft.AspNetCore.Http;
using System.Security.Claims;
using tHerdBackend.SharedApi.Infrastructure.Auth;

namespace tHerdBackend.Tests.USER
{
	/// <summary>帶著過期憑證的請求要回 401，不能當成訪客處理</summary>
	public class ExpiredSignInTests
	{
		[Theory]
		[InlineData("/api/cs/tickets", true, false, false)]
		[InlineData("/api/cs/tickets", true, true, true)]
		[InlineData("/api/cs/tickets", false, false, true)]
		[InlineData("/chatHub/negotiate", true, false, false)]
		[InlineData("/api/auth/refresh", true, false, true)]
		[InlineData("/api/auth/logout", true, false, true)]
		public async Task 只擋帶了憑證卻沒有通過的請求(string path, bool hasToken, bool isSignedIn, bool isHandled)
		{
			var handled = false;
			var context = new DefaultHttpContext();
			context.Request.Path = path;
			if (hasToken) context.Request.Headers.Authorization = "Bearer x";
			if (isSignedIn) context.User = new ClaimsPrincipal(new ClaimsIdentity("Bearer"));

			await new ExpiredSignInMiddleware(_ =>
			{
				handled = true;
				return Task.CompletedTask;
			}).InvokeAsync(context);

			Assert.Equal(isHandled, handled);
			Assert.Equal(isHandled ? StatusCodes.Status200OK : StatusCodes.Status401Unauthorized, context.Response.StatusCode);
		}
	}
}
