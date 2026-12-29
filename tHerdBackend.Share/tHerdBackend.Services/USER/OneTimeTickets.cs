using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Distributed;
using System.Security.Cryptography;
using System.Text.Json;

namespace tHerdBackend.Services.USER
{
	/// <summary>登入走到一半時的暫時代碼：瀏覽器只拿到一串亂數，內容留在伺服器</summary>
	public class OneTimeTickets
	{
		/// <summary>Google 登入完成，前台拿代碼來換登入憑證。只在轉址的那一下用到</summary>
		public static readonly Kind External = new("external", TimeSpan.FromMinutes(1));

		/// <summary>密碼或 Google 已經通過，等著輸入兩步驟驗證碼</summary>
		public static readonly Kind TwoFactor = new("two-factor", TimeSpan.FromMinutes(5));

		public sealed record Kind(string Name, TimeSpan Lifetime);
		public sealed record Ticket(string UserId, bool RememberMe);

		private readonly IDistributedCache _cache;
		private readonly SemaphoreSlim _taking = new(1, 1);

		public OneTimeTickets(IDistributedCache cache) => _cache = cache;

		public async Task<string> CreateAsync(Kind kind, Ticket ticket)
		{
			var code = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
			await _cache.SetStringAsync(Key(kind, code), JsonSerializer.Serialize(ticket),
				new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = kind.Lifetime });
			return code;
		}

		public async Task<Ticket?> FindAsync(Kind kind, string? code)
		{
			var json = string.IsNullOrEmpty(code) ? null : await _cache.GetStringAsync(Key(kind, code));
			return json == null ? null : JsonSerializer.Deserialize<Ticket>(json);
		}

		/// <summary>取出並作廢。同一個代碼同時送來兩次，只有一次拿得到</summary>
		public async Task<Ticket?> TakeAsync(Kind kind, string? code)
		{
			await _taking.WaitAsync();
			try
			{
				var ticket = await FindAsync(kind, code);
				if (ticket != null) await _cache.RemoveAsync(Key(kind, code!));
				return ticket;
			}
			finally
			{
				_taking.Release();
			}
		}

		private static string Key(Kind kind, string code) => $"ticket:{kind.Name}:{code}";
	}
}
