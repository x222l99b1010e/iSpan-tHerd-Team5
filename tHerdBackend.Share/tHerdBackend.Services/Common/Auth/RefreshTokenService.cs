using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;
using System.Text;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.Common.Auth
{
	public class RefreshTokenService : IRefreshTokenService
	{
		// 兩個分頁幾乎同時續期時，剛換掉的那張還會再出現一次
		private static readonly TimeSpan TabGrace = TimeSpan.FromSeconds(30);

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
			if (token.RevokedAtUtc is { } revokedAt && !await IsReplacementUnusedAsync(token))
			{
				if (await IsStolenAsync(token, revokedAt)) await RevokeAllForUserAsync(token.UserId, "reuse detected");
				throw Revoked();
			}
			return new RefreshTokenInfo(token.Id, token.UserId);
		}

		private static SecurityTokenException Revoked() => new("續期憑證已作廢");

		// 換出來的那張還有效也還沒用過，多半是沒有送到瀏覽器（剛打開就關掉、斷線），這一張可以再換一次。
		// 登出、改密碼之後換出來的那張也作廢了，就不能再用
		private async Task<bool> IsReplacementUnusedAsync(RefreshToken token)
			=> !WasOverwritten(token) && await _db.RefreshTokens.AnyAsync(next => next.Id == token.ReplacedByTokenId && next.RevokedAtUtc == null);

		// 重發時被蓋掉的那張指回比較早的憑證。它應該沒有人拿到，出現就表示有兩個人各拿一張
		private static bool WasOverwritten(RefreshToken token) => token.ReplacedByTokenId < token.Id;

		private async Task<bool> IsStolenAsync(RefreshToken token, DateTime revokedAt)
			=> WasOverwritten(token)
				|| (DateTime.UtcNow - revokedAt >= TabGrace
					&& await _db.RefreshTokens.AnyAsync(next => next.Id == token.ReplacedByTokenId && next.ReplacedByTokenId != null));

		public Task<string> RotateAsync(RefreshTokenInfo current, string newJwtId, TimeSpan lifetime)
			=> _db.InTransactionAsync(async () =>
			{
				var (plain, newId) = await AddAsync(current.UserId, newJwtId, lifetime);
				var now = DateTime.UtcNow;
				var replaced = await _db.RefreshTokens
					.Where(x => x.Id == current.Id && x.RevokedAtUtc == null)
					.ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAtUtc, (DateTime?)now).SetProperty(x => x.ReplacedByTokenId, (long?)newId));
				if (replaced == 0) await ReplaceAgainAsync(current.Id, newId, now);
				return plain;
			});

		private async Task ReplaceAgainAsync(long tokenId, long newId, DateTime now)
		{
			var token = await _db.RefreshTokens.AsNoTracking().FirstAsync(x => x.Id == tokenId);
			if (!await IsReplacementUnusedAsync(token)) throw Revoked();

			// 剛換掉的可能是兩個分頁同時續期，兩張都要能用；過了這段時間就只留新的
			var revokedAt = token.RevokedAtUtc;
			if (now - revokedAt >= TabGrace)
			{
				var overwritten = await _db.RefreshTokens
					.Where(x => x.Id == token.ReplacedByTokenId && x.RevokedAtUtc == null)
					.ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAtUtc, (DateTime?)now).SetProperty(x => x.ReplacedByTokenId, (long?)tokenId));
				if (overwritten == 0) throw Revoked();
				revokedAt = now;
			}
			await _db.RefreshTokens.Where(x => x.Id == tokenId)
				.ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAtUtc, revokedAt).SetProperty(x => x.ReplacedByTokenId, (long?)newId));
		}

		public async Task SignOutAsync(string refreshTokenPlain)
		{
			var hash = Hash(refreshTokenPlain);
			var id = await _db.RefreshTokens.Where(x => x.TokenHash == hash).Select(x => (long?)x.Id).FirstOrDefaultAsync();
			var done = new HashSet<long>();
			while (id is { } current && done.Add(current))
			{
				// 先作廢再看換成哪一張：正在續期的會停在這裡等，或是換不成
				await RevokeAsync(current, "sign out");
				id = await _db.RefreshTokens.Where(x => x.Id == current).Select(x => x.ReplacedByTokenId).FirstOrDefaultAsync();
			}
		}

		private async Task RevokeAsync(long tokenId, string reason)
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
