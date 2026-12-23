using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Services.Common;

namespace tHerdBackend.Services.CNT
{
	/// <summary>背景服務：定期執行時間已到的文章排程</summary>
	public class ArticleScheduleWorker : PeriodicWorker
	{
		private bool _started;

		public ArticleScheduleWorker(IServiceScopeFactory scopes, ILogger<ArticleScheduleWorker> logger)
			: base(scopes, logger, TimeSpan.FromSeconds(15)) { }

		protected override async Task RunAsync(IServiceProvider services, CancellationToken ct)
		{
			var schedules = services.GetRequiredService<IArticleScheduleAdminService>();
			if (!_started && await schedules.ResetInterruptedAsync(ct) is > 0 and var count)
				Logger.LogWarning("{Count} 筆文章排程上次執行到一半中斷，重新執行", count);
			_started = true;
			await schedules.RunDueAsync(ct);
		}
	}
}
