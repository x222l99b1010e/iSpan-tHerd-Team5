using tHerdBackend.Core.ValueObjects;

namespace tHerdBackend.SharedApi.Infrastructure.Auth
{
	/// <summary>
	/// 帶了登入憑證但沒有通過（過期、改過密碼）時回 401，前台會續期後重送。
	/// 不用登入也能用的端點如果照常處理，會員會被當成訪客，資料就存錯
	/// </summary>
	public class ExpiredSignInMiddleware
	{
		// 登入、續期、登出本來就會帶著過期的憑證過來
		private const string SignInPath = "/api/auth";

		private readonly RequestDelegate _next;

		public ExpiredSignInMiddleware(RequestDelegate next) => _next = next;

		public Task InvokeAsync(HttpContext context)
		{
			var isRejected = context.Request.Headers.Authorization.Count > 0 && context.User.Identity?.IsAuthenticated != true;
			if (!isRejected || context.Request.Path.StartsWithSegments(SignInPath)) return _next(context);

			context.Response.StatusCode = StatusCodes.Status401Unauthorized;
			return context.Response.WriteAsJsonAsync(ApiResponse<object>.Fail("登入已過期，請重新登入"), context.RequestAborted);
		}
	}
}
