using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace tHerdBackend.Services.Common
{
	/// <summary>
	/// 每隔一段時間做一次的背景工作，啟動時先做一次。只在一個網站註冊（後台或前台 API），才不會重複執行。
	/// 每次用新的 scope；出錯只記錄，下一輪再試
	/// </summary>
	public abstract class PeriodicWorker : BackgroundService
	{
		private readonly IServiceScopeFactory _scopes;
		private readonly TimeSpan _interval;

		protected PeriodicWorker(IServiceScopeFactory scopes, ILogger logger, TimeSpan interval)
		{
			_scopes = scopes;
			_interval = interval;
			Logger = logger;
		}

		protected ILogger Logger { get; }

		protected abstract Task RunAsync(IServiceProvider services, CancellationToken ct);

		protected override async Task ExecuteAsync(CancellationToken stoppingToken)
		{
			using var timer = new PeriodicTimer(_interval);
			try
			{
				do
				{
					try
					{
						using var scope = _scopes.CreateScope();
						await RunAsync(scope.ServiceProvider, stoppingToken);
					}
					catch (Exception ex) when (ex is not OperationCanceledException)
					{
						Logger.LogError(ex, "{Worker} 執行時發生錯誤，下一輪再試", GetType().Name);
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
