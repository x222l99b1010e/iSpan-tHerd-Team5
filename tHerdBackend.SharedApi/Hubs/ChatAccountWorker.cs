using tHerdBackend.Services.Common;
using tHerdBackend.SharedApi.Infrastructure.Auth;

namespace tHerdBackend.SharedApi.Hubs
{
	/// <summary>
	/// 背景服務：聊天室連上之後不會再檢查登入，所以每分鐘確認一次，
	/// 帳號停用、改密碼或改兩步驟驗證的就斷線，不能繼續看客人的對話。帳號還有效的，網頁會拿新的憑證自動重連
	/// </summary>
	public class ChatAccountWorker : PeriodicWorker
	{
		private readonly ChatPresence _presence;

		public ChatAccountWorker(IServiceScopeFactory scopes, ChatPresence presence, ILogger<ChatAccountWorker> logger)
			: base(scopes, logger, TimeSpan.FromMinutes(1)) => _presence = presence;

		protected override async Task RunAsync(IServiceProvider services, CancellationToken ct)
		{
			var signedIn = _presence.SignedIn;
			if (signedIn.Count == 0) return;

			var stamps = await services.GetRequiredService<AccountStatusCheck>().CurrentStampsAsync(signedIn.Select(c => c.UserId).Distinct().ToList(), ct);
			foreach (var connection in signedIn.Where(c => stamps.GetValueOrDefault(c.UserId) != c.Stamp))
			{
				Logger.LogInformation("帳號 {UserId} 的登入已經失效，中斷聊天室連線", connection.UserId);
				connection.Abort();
			}
		}
	}
}
