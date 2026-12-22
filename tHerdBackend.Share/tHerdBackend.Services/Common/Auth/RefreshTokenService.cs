using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.Common.Auth
{
	public class RefreshTokenService : IRefreshTokenService
	{
		private readonly ApplicationDbContext _db;
		private readonly ILogger<RefreshTokenService> _logger;

		public RefreshTokenService(ApplicationDbContext db, ILogger<RefreshTokenService> logger)
		{
			_db = db;
			_logger = logger;
		}

		public async Task<(string plainToken, RefreshTokenInfo saved)> IssueAsync(
			string userId, string jwtId, TimeSpan? lifetime = null)
		{
			var plain = GenerateSecureRandom(64);
			var hash = Sha256(plain);

			var entity = new RefreshToken
			{
				UserId = userId,
				TokenHash = hash,
				JwtId = jwtId,
				ExpiresAtUtc = DateTime.UtcNow.Add(lifetime ?? TimeSpan.FromDays(14))
			};

			_db.RefreshTokens.Add(entity);
			await _db.SaveChangesAsync();

			return (plain, ToInfo(entity));
		}

		public async Task<(string userId, RefreshTokenInfo current)> ValidateAsync(string refreshTokenPlain)
		{
			var hash = Sha256(refreshTokenPlain);
			var now = DateTime.UtcNow;

			var entity = await _db.RefreshTokens.AsTracking()
				.FirstOrDefaultAsync(x => x.TokenHash == hash)
				?? throw new SecurityTokenException("Refresh token 不存在");

			if (entity.RevokedAtUtc.HasValue)
			{
				// 已撤銷的 token 又被拿來用，表示可能外洩：把這個使用者的 refresh token 全部撤銷
				await RevokeAllForUserAsync(entity.UserId, "reuse detected");
				throw new SecurityTokenException("Refresh token 已撤銷（疑似重放）");
			}

			if (entity.ExpiresAtUtc < now)
				throw new SecurityTokenException("Refresh token 已過期");

			return (entity.UserId, ToInfo(entity));
		}

		public async Task<(string plainToken, RefreshTokenInfo saved)> RotateAsync(
			RefreshTokenInfo current, string newJwtId, string userId, TimeSpan? lifetime = null)
		{
			// 條件式撤銷舊 token：只有還沒撤銷的那筆會被更新；0 筆表示同時有別的請求先換走了
			var now = DateTime.UtcNow;
			var revoked = await _db.RefreshTokens
				.Where(x => x.Id == current.Id && x.RevokedAtUtc == null)
				.ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAtUtc, (DateTime?)now));
			if (revoked == 0)
				throw new SecurityTokenException("Refresh token 已被使用");

			// 建新 token
			var (plain, saved) = await IssueAsync(userId, newJwtId, lifetime);

			// chain 關聯
			await _db.RefreshTokens
				.Where(x => x.Id == current.Id)
				.ExecuteUpdateAsync(s => s.SetProperty(x => x.ReplacedByTokenId, (long?)saved.Id));

			return (plain, saved);
		}

		public async Task RevokeAsync(long tokenId, string reason = "revoked")
		{
			var entity = await _db.RefreshTokens.FindAsync(tokenId);
			if (entity is null) return;
			if (!entity.RevokedAtUtc.HasValue)
			{
				entity.RevokedAtUtc = DateTime.UtcNow;
				await _db.SaveChangesAsync();
				_logger.LogInformation("撤銷 refresh token {TokenId}：{Reason}", tokenId, reason);
			}
		}

		public async Task RevokeAllForUserAsync(string userId, string reason = "revoked")
		{
			var now = DateTime.UtcNow;
			var count = await _db.RefreshTokens
				.Where(x => x.UserId == userId && x.RevokedAtUtc == null && x.ExpiresAtUtc > now)
				.ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAtUtc, (DateTime?)now));
			_logger.LogInformation("撤銷帳號 {UserId} 的 {Count} 個 refresh token：{Reason}", userId, count, reason);
		}

		// ===== helpers =====
		private static string GenerateSecureRandom(int bytes)
		{
			var buffer = RandomNumberGenerator.GetBytes(bytes);
			return Convert.ToBase64String(buffer);
		}

		private static string Sha256(string input)
		{
			using var sha = SHA256.Create();
			var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
			return Convert.ToHexString(bytes);
		}

		private static RefreshTokenInfo ToInfo(RefreshToken e) =>
			new(e.Id, e.UserId, e.JwtId, e.ExpiresAtUtc, e.RevokedAtUtc, e.ReplacedByTokenId);
	}
}
