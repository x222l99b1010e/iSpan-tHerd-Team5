using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Services.Common;

namespace tHerdBackend.Services.CS
{
	/// <summary>背景服務：每天刪掉超過保留天數的即時客服對話。天數是設定檔的 CustomerChat:KeepDays</summary>
	public class ChatRetentionWorker : PeriodicWorker
	{
		private const int DefaultKeepDays = 180;

		private readonly int _keepDays;

		public ChatRetentionWorker(IServiceScopeFactory scopes, ILogger<ChatRetentionWorker> logger, IConfiguration config) : base(scopes, logger, TimeSpan.FromDays(1))
		{
			_keepDays = config.GetValue("CustomerChat:KeepDays", DefaultKeepDays);
			if (_keepDays < 1) throw new InvalidOperationException("CustomerChat:KeepDays 至少要 1 天");
		}

		protected override async Task RunAsync(IServiceProvider services, CancellationToken ct)
		{
			var deleted = await services.GetRequiredService<ChatSessionService>().DeleteBeforeAsync(TaiwanTime.Now.AddDays(-_keepDays), ct);
			if (deleted > 0) Logger.LogInformation("刪除了 {Count} 則超過 {Days} 天的即時客服訊息", deleted, _keepDays);
		}
	}
}
