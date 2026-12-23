using System.Security.Claims;
using tHerdBackend.Core.DTOs.USER;

namespace tHerdBackend.Core.Abstractions.Security
{
	public interface IJwtTokenService
	{
		/// <summary>簽一張登入憑證。extra 是只有某個用途才需要的項目，例如後台連聊天室</summary>
		(string token, DateTime expiresAtUtc, string jti) Generate(ApplicationUser user, IList<string> roles, params Claim[] extra);
	}
}
