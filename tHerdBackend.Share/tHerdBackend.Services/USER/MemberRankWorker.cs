using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using tHerdBackend.Services.Common;

namespace tHerdBackend.Services.USER
{
	/// <summary>背景服務：會員等級到期後保級或降級。等級都在年底到期，每小時看一次，元旦凌晨開始處理，一小時最多 200 位</summary>
	public class MemberRankWorker : PeriodicWorker
	{
		private int _after;

		public MemberRankWorker(IServiceScopeFactory scopes, ILogger<MemberRankWorker> logger)
			: base(scopes, logger, TimeSpan.FromHours(1)) { }

		protected override async Task RunAsync(IServiceProvider services, CancellationToken ct)
		{
			var (count, next) = await services.GetRequiredService<MemberRankService>().CheckExpiredAsync(_after, ct);
			_after = next;
			if (count > 0) Logger.LogInformation("{Count} 位會員的等級到期，已經重新計算", count);
		}
	}
}
