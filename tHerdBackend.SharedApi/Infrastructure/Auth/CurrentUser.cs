using System.Security.Claims;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Services.Common.Auth;

namespace tHerdBackend.SharedApi.Infrastructure.Auth
{
	/// <summary>
	/// 前台 API 的操作人，給前後台共用的服務寫建立者、修改者用。控制器要會員編號時用 ICurrentUserService
	/// </summary>
	public class CurrentUser : ICurrentUser
	{
		private readonly IHttpContextAccessor _http;

		public CurrentUser(IHttpContextAccessor http) => _http = http;

		private ClaimsPrincipal? User => _http.HttpContext?.User;

		public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;
		public string Id => User?.FindFirstValue("sub") ?? "0";
		public string? Email => User?.FindFirstValue("email");
		public string? FullName => User?.FindFirstValue("name");
		public int UserNumberId => int.TryParse(User?.FindFirstValue(JwtTokenService.UserNumberIdClaim), out var id) ? id : 0;
	}
}
