using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;
using System.Text;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.Common.Auth
{
	public class RefreshTokenService : IRefreshTokenService
	{
		// 兩個分頁幾乎同時續期，或是新的憑證沒傳回瀏覽器時，剛換掉的那張還能再換一次；超過就當成被盜用
		private static readonly TimeSpan ReplacedGrace = TimeSpan.FromSeconds(30);

		private readonly ApplicationDbContext _db;
		private readonly ILogger<RefreshTokenService> _logger;

		public RefreshTokenService(ApplicationDbContext db, ILogger<RefreshTokenService> logger)
		{
			_db = db;
			_logger = logger;
		}

		public async Task<string> IssueAsync(string userId, string jwtId, TimeSpan lifetime)
			=> (await AddAsync(userId, jwtId, lifetime)).plain;

		private async Task<(string plain, long id)> AddAsync(string userId, string jwtId, TimeSpan lifetime)
		{
			var now = DateTime.UtcNow;
			await _db.RefreshTokens.Where(x => x.UserId == userId && x.ExpiresAtUtc < now).ExecuteDeleteAsync();

			var plain = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
			var entity = new RefreshToken { UserId = userId, TokenHash = Hash(plain), JwtId = jwtId, ExpiresAtUtc = now.Add(lifetime) };
			_db.RefreshTokens.Add(entity);
			await _db.SaveChangesAsync();
			return (plain, entity.Id);
		}

		public async Task<RefreshTokenInfo> ValidateAsync(string refreshTokenPlain)
		{
			var hash = Hash(refreshTokenPlain);
			var token = await _db.RefreshTokens.AsNoTracking().FirstOrDefaultAsync(x => x.TokenHash == hash)
				?? throw new SecurityTokenException("續期憑證不存在");

			if (token.ExpiresAtUtc < DateTime.UtcNow) throw new SecurityTokenException("續期憑證已過期");
			if (token.RevokedAtUtc is { } revokedAt && !await IsJustReplacedAsync(token.Id))
			{
				if (token.ReplacedByTokenId != null && DateTime.UtcNow - revokedAt >= ReplacedGrace)
					await RevokeAllForUserAsync(token.UserId, "reuse detected");
				throw new SecurityTokenException("續期憑證已作廢");
			}
			return new RefreshTokenInfo(token.Id, token.UserId);
		}

		public async Task<string> RotateAsync(RefreshTokenInfo current, string newJwtId, TimeSpan lifetime)
		{
			var (plain, newId) = await AddAsync(current.UserId, newJwtId, lifetime);
			var now = DateTime.UtcNow;
			var replaced = await _db.RefreshTokens
				.Where(x => x.Id == current.Id && x.RevokedAtUtc == null)
				.ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAtUtc, (DateTime?)now).SetProperty(x => x.ReplacedByTokenId, (long?)newId));
			if (replaced == 0 && !await IsJustReplacedAsync(current.Id))
			{
				await RevokeAsync(newId, "rotated after revoked");
				throw new SecurityTokenException("續期憑證已作廢");
			}
			return plain;
		}

		// 換出來的那張也要還有效：登出、改密碼之後，寬限時間內也不能再用
		private Task<bool> IsJustReplacedAsync(long tokenId)
		{
			var since = DateTime.UtcNow - ReplacedGrace;
			return _db.RefreshTokens.AnyAsync(x => x.Id == tokenId && x.RevokedAtUtc > since
				&& _db.RefreshTokens.Any(next => next.Id == x.ReplacedByTokenId && next.RevokedAtUtc == null));
		}

		public async Task RevokeAsync(long tokenId, string reason = "revoked")
		{
			var now = DateTime.UtcNow;
			var count = await _db.RefreshTokens
				.Where(x => x.Id == tokenId && x.RevokedAtUtc == null)
				.ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAtUtc, (DateTime?)now));
			if (count > 0) _logger.LogInformation("撤銷續期憑證 {TokenId}：{Reason}", tokenId, reason);
		}

		public async Task RevokeAllForUserAsync(string userId, string reason = "revoked")
		{
			var now = DateTime.UtcNow;
			var count = await _db.RefreshTokens
				.Where(x => x.UserId == userId && x.RevokedAtUtc == null && x.ExpiresAtUtc > now)
				.ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAtUtc, (DateTime?)now));
			_logger.LogInformation("撤銷帳號 {UserId} 的 {Count} 個續期憑證：{Reason}", userId, count, reason);
		}

		private static string Hash(string plain) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(plain)));
	}
}
