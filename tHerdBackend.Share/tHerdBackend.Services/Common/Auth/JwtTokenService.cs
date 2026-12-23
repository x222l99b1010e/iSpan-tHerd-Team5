using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;

namespace tHerdBackend.Services.Common.Auth
{
	public class JwtTokenService : IJwtTokenService
	{
		public const string StampClaim = "stamp";
		public const string UserNumberIdClaim = "user_number_id";
		private static readonly TimeSpan Lifetime = TimeSpan.FromHours(2);

		private readonly IConfiguration _config;

		public JwtTokenService(IConfiguration config) => _config = config;

		public (string token, DateTime expiresAtUtc, string jti) Generate(ApplicationUser user, IList<string> roles, params Claim[] extra)
		{
			var jwt = _config.GetSection("Jwt");
			var signingKey = jwt["SigningKey"] ?? throw new InvalidOperationException("沒有設定 Jwt:SigningKey");
			var jti = Guid.NewGuid().ToString("N");
			var claims = new List<Claim>
			{
				new("jti", jti),
				new("sub", user.Id),
				new("email", user.Email ?? string.Empty),
				new("name", $"{user.LastName}{user.FirstName}"),
				new(UserNumberIdClaim, user.UserNumberId.ToString()),
				new(StampClaim, Fingerprint(user.SecurityStamp))
			};
			claims.AddRange(roles.Select(role => new Claim("role", role)));
			claims.AddRange(extra);

			var now = DateTime.UtcNow;
			var token = new JwtSecurityToken(
				issuer: jwt["Issuer"],
				audience: jwt["Audience"],
				claims: claims,
				notBefore: now,
				expires: now.Add(Lifetime),
				signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256));
			return (new JwtSecurityTokenHandler().WriteToken(token), now.Add(Lifetime), jti);
		}

		/// <summary>安全戳記的指紋。憑證的內容誰都解得開，不能直接放戳記；改密碼、停用、改兩步驟驗證後指紋就對不上</summary>
		public static string Fingerprint(string? securityStamp)
			=> Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(securityStamp ?? "")), 0, 16);
	}
}
