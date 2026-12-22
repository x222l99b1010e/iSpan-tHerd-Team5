using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.Interfaces.CNT;

namespace tHerdBackend.Services.CNT
{
	/// <summary>背景服務：定期執行時間已到的文章排程。只在後台註冊</summary>
	public class ArticleScheduleWorker : BackgroundService
	{
		private static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);

		private readonly IServiceScopeFactory _scopes;
		private readonly ILogger<ArticleScheduleWorker> _logger;

		public ArticleScheduleWorker(IServiceScopeFactory scopes, ILogger<ArticleScheduleWorker> logger)
		{
			_scopes = scopes;
			_logger = logger;
		}

		protected override async Task ExecuteAsync(CancellationToken stoppingToken)
		{
			var started = false;
			using var timer = new PeriodicTimer(Interval);
			try
			{
				do
				{
					try
					{
						using var scope = _scopes.CreateScope();
						var schedules = scope.ServiceProvider.GetRequiredService<IArticleScheduleAdminService>();
						if (!started && await schedules.ResetInterruptedAsync(stoppingToken) is > 0 and var count)
							_logger.LogWarning("{Count} 筆文章排程上次執行到一半中斷，重新執行", count);
						started = true;
						await schedules.RunDueAsync(stoppingToken);
					}
					catch (Exception ex) when (ex is not OperationCanceledException)
					{
						_logger.LogError(ex, "檢查文章排程時發生錯誤，下一輪再試");
					}
				}
				while (await timer.WaitForNextTickAsync(stoppingToken));
			}
			catch (OperationCanceledException)
			{
				// 網站關閉
			}
		}
	}
}
