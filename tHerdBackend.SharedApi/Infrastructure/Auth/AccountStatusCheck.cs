using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.Common.Auth;

namespace tHerdBackend.SharedApi.Infrastructure.Auth
{
	/// <summary>
	/// 登入憑證簽出去之後，帳號可能被停用、改密碼或改兩步驟驗證，每次使用都要再確認。
	/// 結果留一分鐘，所以最多一分鐘後失效
	/// </summary>
	public class AccountStatusCheck
	{
		private static readonly TimeSpan CacheTime = TimeSpan.FromMinutes(1);

		private readonly ApplicationDbContext _db;
		private readonly IMemoryCache _cache;

		public AccountStatusCheck(ApplicationDbContext db, IMemoryCache cache)
		{
			_db = db;
			_cache = cache;
		}

		public async Task<bool> IsValidAsync(string? userId, string? stamp)
		{
			if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(stamp)) return false;

			var key = CacheKey(userId);
			if (_cache.TryGetValue(key, out string? cached) && cached == stamp) return true;

			// 和留著的不同時重查一次：可能是剛改完密碼，拿到了新的憑證
			var user = await _db.Users.AsNoTracking().Where(u => u.Id == userId)
				.Select(u => new { u.IsActive, u.SecurityStamp }).FirstOrDefaultAsync();
			if (user is not { IsActive: true }) return false;
			var current = JwtTokenService.Fingerprint(user.SecurityStamp);
			_cache.Set(key, current, CacheTime);
			return current == stamp;
		}

		/// <summary>這些帳號現在的指紋，直接查資料庫。停用或不存在的帳號不在裡面</summary>
		public Task<Dictionary<string, string>> CurrentStampsAsync(IReadOnlyCollection<string> userIds, CancellationToken ct = default)
			=> _db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id) && u.IsActive)
				.ToDictionaryAsync(u => u.Id, u => JwtTokenService.Fingerprint(u.SecurityStamp), ct);

		/// <summary>帳號剛刪除時不等快取到期，憑證馬上失效</summary>
		public void Forget(string userId) => _cache.Remove(CacheKey(userId));

		private static string CacheKey(string userId) => "account-stamp:" + userId;
	}
}
