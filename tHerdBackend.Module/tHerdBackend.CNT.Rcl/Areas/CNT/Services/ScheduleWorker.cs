using tHerdBackend.CNT.Rcl.Areas.CNT.ViewModels.Enums;
using tHerdBackend.Infra.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// 在 Admin 的 Program.cs 註冊：builder.Services.AddHostedService<ScheduleWorker>();
namespace tHerdBackend.CNT.Rcl.Areas.CNT.Services
{
	/// <summary>
	/// 背景服務：定期檢查 CNT_Schedule，執行到期的排程。
	/// - 發布文章：文章狀態改成已發佈（沒有發佈日期就補上排程時間）
	/// - 下架文章：已發佈的文章改成下架（封存）
	/// - 精選、取消精選：文章沒有對應欄位，只記錄完成
	/// - 發布優惠券：這個模組沒有對應功能，標記失敗並記 log
	/// 狀態更新與文章異動在同一次儲存，不會出現「文章改了、排程還是待執行」。
	/// </summary>
	public class ScheduleWorker : BackgroundService
	{
		private readonly IServiceScopeFactory _scopeFactory;
		private readonly ILogger<ScheduleWorker> _logger;

		private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(15); // 每 15 秒檢查一次
		private const int BatchSize = 20; // 一次最多處理多少筆

		private static readonly string Pending = ((int)ScheduleStatus.Pending).ToString();
		private static readonly string Processing = ((int)ScheduleStatus.Processing).ToString();
		private static readonly string Done = ((int)ScheduleStatus.Done).ToString();
		private static readonly string Failed = ((int)ScheduleStatus.Failed).ToString();

		public ScheduleWorker(IServiceScopeFactory scopeFactory, ILogger<ScheduleWorker> logger)
		{
			_scopeFactory = scopeFactory;
			_logger = logger;
		}

		protected override async Task ExecuteAsync(CancellationToken stoppingToken)
		{
			_logger.LogInformation("ScheduleWorker 啟動");

			await ResetInterruptedAsync(stoppingToken);

			while (!stoppingToken.IsCancellationRequested)
			{
				try
				{
					await RunOnceAsync(stoppingToken);
				}
				catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
				{
					break;
				}
				catch (Exception ex)
				{
					_logger.LogError(ex, "ScheduleWorker 發生例外");
				}

				try
				{
					await Task.Delay(PollInterval, stoppingToken);
				}
				catch (OperationCanceledException)
				{
					break;
				}
			}

			_logger.LogInformation("ScheduleWorker 已停止");
		}

		// 上次程式中斷時停在「執行中」的排程，改回待執行（動作都是設定狀態，重跑不會出事）
		private async Task ResetInterruptedAsync(CancellationToken ct)
		{
			try
			{
				using var scope = _scopeFactory.CreateScope();
				var db = scope.ServiceProvider.GetRequiredService<tHerdDBContext>();
				var n = await db.CntSchedules
					.Where(s => s.Status == Processing)
					.ExecuteUpdateAsync(set => set.SetProperty(s => s.Status, Pending), ct);
				if (n > 0)
					_logger.LogWarning("ScheduleWorker 將 {Count} 筆中斷的排程改回待執行", n);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				_logger.LogError(ex, "ScheduleWorker 重設中斷排程失敗");
			}
		}

		private async Task RunOnceAsync(CancellationToken ct)
		{
			using var scope = _scopeFactory.CreateScope();
			var db = scope.ServiceProvider.GetRequiredService<tHerdDBContext>();

			// 只先取編號（舊的先做），逐筆搶單、處理
			var dueIds = await db.CntSchedules
				.Where(s => s.Status == Pending && s.ScheduledDate <= DateTime.Now)
				.OrderBy(s => s.ScheduledDate).ThenBy(s => s.ScheduleId)
				.Select(s => s.ScheduleId)
				.Take(BatchSize)
				.ToListAsync(ct);

			foreach (var id in dueIds)
			{
				ct.ThrowIfCancellationRequested();

				// 待執行 → 執行中一次完成：兩個執行個體不會同時處理同一筆
				var claimed = await db.CntSchedules
					.Where(s => s.ScheduleId == id && s.Status == Pending)
					.ExecuteUpdateAsync(set => set.SetProperty(s => s.Status, Processing), ct);
				if (claimed == 0)
					continue;

				db.ChangeTracker.Clear();
				try
				{
					var schedule = await db.CntSchedules.FirstAsync(s => s.ScheduleId == id, ct);
					schedule.Status = await ApplyAsync(db, schedule, ct);
					await db.SaveChangesAsync(ct);
				}
				catch (Exception ex) when (ex is not OperationCanceledException)
				{
					_logger.LogError(ex, "處理排程失敗：ScheduleId={ScheduleId}", id);
					db.ChangeTracker.Clear(); // 丟掉還沒存的文章異動，只把排程標成失敗
					await db.CntSchedules
						.Where(s => s.ScheduleId == id)
						.ExecuteUpdateAsync(set => set.SetProperty(s => s.Status, Failed), CancellationToken.None);
				}
			}
		}

		// 依動作異動文章（只改追蹤中的實體，不在這裡儲存），回傳這筆排程的新狀態
		private async Task<string> ApplyAsync(tHerdDBContext db, CntSchedule schedule, CancellationToken ct)
		{
			if (!int.TryParse(schedule.ActionType, out var code) || !Enum.IsDefined(typeof(ActionType), code))
			{
				_logger.LogWarning("排程 {ScheduleId} 的動作代碼不支援：{ActionType}", schedule.ScheduleId, schedule.ActionType);
				return Failed;
			}

			var action = (ActionType)code;

			if (action == ActionType.PublishCoupon || action == ActionType.ClearAllSchedules)
			{
				_logger.LogWarning("排程 {ScheduleId} 的動作 {Action} 目前沒有對應功能，標記失敗", schedule.ScheduleId, action);
				return Failed;
			}

			var page = await db.CntPages.FirstOrDefaultAsync(p => p.PageId == schedule.PageId, ct);
			var deleted = ((int)PageStatus.Deleted).ToString();
			if (page == null || page.IsDeleted || page.Status == deleted)
			{
				_logger.LogWarning("排程 {ScheduleId} 的文章 {PageId} 不存在或已刪除，標記失敗", schedule.ScheduleId, schedule.PageId);
				return Failed;
			}

			var published = ((int)PageStatus.Published).ToString();
			var archived = ((int)PageStatus.Archived).ToString();

			switch (action)
			{
				case ActionType.PublishPage:
					if (page.Status != published)
					{
						page.Status = published;
						page.PublishedDate ??= schedule.ScheduledDate;
						page.RevisedDate = DateTime.Now;
					}
					_logger.LogInformation("PageId={PageId} 已依排程發布", page.PageId);
					break;

				case ActionType.UnpublishPage:
					if (page.Status == published)
					{
						page.Status = archived;
						page.RevisedDate = DateTime.Now;
					}
					_logger.LogInformation("PageId={PageId} 已依排程下架", page.PageId);
					break;

				case ActionType.Featured:
				case ActionType.Unfeatured:
					// 文章沒有「精選」欄位，只記錄排程已到期
					_logger.LogInformation("PageId={PageId} 排程 {Action} 已到期（只記錄）", page.PageId, action);
					break;
			}

			return Done;
		}
	}
}
