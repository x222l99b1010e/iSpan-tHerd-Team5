using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.USER;
using tHerdBackend.Services.Common.Auth;

namespace tHerdBackend.Services.Common.Auth
{
	public class CurrentUserService : ICurrentUserService
	{
		private const string NotSignedIn = "請先登入";

		private readonly IHttpContextAccessor _http;
		private readonly ApplicationDbContext _db;
		private ApplicationUser? _user;

		public CurrentUserService(IHttpContextAccessor http, ApplicationDbContext db)
		{
			_http = http;
			_db = db;
		}

		private ClaimsPrincipal? Principal => _http.HttpContext?.User is { Identity.IsAuthenticated: true } user ? user : null;
		private string UserId => Principal?.FindFirstValue("sub") ?? throw new UnauthorizedAccessException(NotSignedIn);

		public int? TryGetUserNumberId()
			=> int.TryParse(Principal?.FindFirstValue(JwtTokenService.UserNumberIdClaim), out var id) && id > 0 ? id : null;

		public int GetRequiredUserNumberId() => TryGetUserNumberId() ?? throw new UnauthorizedAccessException(NotSignedIn);

		public async Task<ApplicationUser> GetRequiredUserAsync(CancellationToken ct = default)
		{
			var id = UserId;
			return _user ??= await _db.Users.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new UnauthorizedAccessException(NotSignedIn);
		}

		public async Task<UserDetailDto> GetRequiredUserDetailAsync(CancellationToken ct = default)
		{
			var id = UserId;
			return await _db.Users.AsNoTracking()
				.Where(x => x.Id == id)
				.Select(x => new UserDetailDto
				{
					Email = x.Email!,
					LastName = x.LastName,
					FirstName = x.FirstName,
					Name = x.LastName + x.FirstName,
					PhoneNumber = x.PhoneNumber,
					Address = x.Address,
					Gender = x.Gender,
					BirthDate = x.BirthDate,
					ReferralCode = x.ReferralCode,
					UsedReferralCode = x.UsedReferralCode,
					CreatedDate = x.CreatedDate,
					Version = ProfileVersion.Of(x.LastName, x.FirstName, x.Email, x.PhoneNumber, x.Gender, x.BirthDate, x.Address)
				})
				.FirstOrDefaultAsync(ct)
				?? throw new UnauthorizedAccessException(NotSignedIn);
		}
	}
}
