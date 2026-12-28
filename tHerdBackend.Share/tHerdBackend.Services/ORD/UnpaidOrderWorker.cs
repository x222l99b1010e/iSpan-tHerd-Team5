using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Services.Common;

namespace tHerdBackend.Services.ORD
{
	/// <summary>背景服務：定期取消超過付款期限的訂單。取消前要向綠界確認，所以放在有綠界設定的前台 API</summary>
	public class UnpaidOrderWorker : PeriodicWorker
	{
		public UnpaidOrderWorker(IServiceScopeFactory scopes, ILogger<UnpaidOrderWorker> logger)
			: base(scopes, logger, TimeSpan.FromMinutes(30)) { }

		protected override async Task RunAsync(IServiceProvider services, CancellationToken ct)
		{
			var cancelled = await services.GetRequiredService<IOrderAdminService>().CancelOverdueAsync(ct);
			if (cancelled > 0) Logger.LogInformation("自動取消 {Count} 張超過期限沒有付款的訂單", cancelled);
		}
	}
}
