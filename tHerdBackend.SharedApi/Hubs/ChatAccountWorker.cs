using tHerdBackend.Services.Common;
using tHerdBackend.Services.CS;
using tHerdBackend.SharedApi.Infrastructure.Auth;

namespace tHerdBackend.SharedApi.Hubs
{
	/// <summary>
	/// 背景服務：聊天室連上之後不會再檢查登入，所以每分鐘確認一次，
	/// 帳號停用、改密碼或改兩步驟驗證的，以及角色不能再用客服模組的就斷線，不能繼續看客人的對話。
	/// 還能用的，網頁會拿新的憑證自動重連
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
			var staff = signedIn.Where(c => c.IsStaff).Select(c => c.UserId).Distinct().ToList();
			var allowed = staff.Count == 0 ? [] : await services.GetRequiredService<ChatSessionService>().StaffWithAccessAsync(staff, ct);
			foreach (var connection in signedIn.Where(c => stamps.GetValueOrDefault(c.UserId) != c.Stamp || (c.IsStaff && !allowed.Contains(c.UserId))))
			{
				Logger.LogInformation("帳號 {UserId} 的登入已經失效或不能再用客服模組，中斷聊天室連線", connection.UserId);
				connection.Abort();
			}
		}
	}
}
