using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using tHerdBackend.Services.Common;

namespace tHerdBackend.Services.CNT
{
	/// <summary>背景服務：會員付了文章的錢但沒有回到網站，或當下查不到結果時，定期向 LINE Pay 補問</summary>
	public class ArticlePaymentWorker : PeriodicWorker
	{
		public ArticlePaymentWorker(IServiceScopeFactory scopes, ILogger<ArticlePaymentWorker> logger)
			: base(scopes, logger, TimeSpan.FromMinutes(5)) { }

		protected override async Task RunAsync(IServiceProvider services, CancellationToken ct)
		{
			var settled = await services.GetRequiredService<ArticlePurchaseService>().SettlePendingAsync(ct);
			if (settled > 0) Logger.LogInformation("補確認了 {Count} 筆文章付款", settled);
		}
	}
}
