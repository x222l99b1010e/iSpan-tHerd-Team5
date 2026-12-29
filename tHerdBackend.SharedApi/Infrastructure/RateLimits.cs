using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using System.Net;
using System.Threading.RateLimiting;
using tHerdBackend.Core.ValueObjects;

namespace tHerdBackend.SharedApi.Infrastructure
{
	/// <summary>同一個來源短時間內的次數上限。會被拿來猜密碼、灌信、灌檔案的端點另外從嚴</summary>
	public static class RateLimits
	{
		/// <summary>登入、驗證碼</summary>
		public const string SignIn = "sign-in";
		/// <summary>會寄信的</summary>
		public const string Mail = "mail";
		/// <summary>會上傳檔案、讓客服處理，或向付款公司開單的</summary>
		public const string Submit = "submit";
		/// <summary>取消訂單，每次都要問付款公司。另外算，才不會用掉結帳的次數</summary>
		public const string Cancel = "cancel";
		/// <summary>常見問題有沒有幫助。訪客清掉 cookie 就是另一個人，只能限制同一個來源的次數</summary>
		public const string Feedback = "feedback";

		private static readonly TimeSpan ShortWindow = TimeSpan.FromMinutes(1);
		private static readonly TimeSpan LongWindow = TimeSpan.FromMinutes(10);

		public static IServiceCollection AddRateLimits(this IServiceCollection services, IConfiguration config)
		{
			services.AddRateLimiter(options =>
			{
				options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http => Limit(http, 600, ShortWindow));
				options.AddPolicy(SignIn, http => Limit(http, 20, ShortWindow));
				options.AddPolicy(Mail, http => Limit(http, 10, LongWindow));
				options.AddPolicy(Submit, http => Limit(http, 10, LongWindow));
				options.AddPolicy(Cancel, http => Limit(http, 10, LongWindow));
				options.AddPolicy(Feedback, http => Limit(http, 30, LongWindow));
				options.OnRejected = async (context, ct) =>
				{
					var policy = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;
					var wait = policy is Mail or Submit or Cancel or Feedback ? LongWindow : ShortWindow;
					context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
					context.HttpContext.Response.Headers.RetryAfter = wait.TotalSeconds.ToString("0");
					await context.HttpContext.Response.WriteAsJsonAsync(ApiResponse<object>.Fail($"操作太頻繁，請 {wait.TotalMinutes:0} 分鐘後再試"), ct);
				};
			});

			// 前面有反向代理時，連線來源都是代理；要設定代理的位址才看得到真正的來源，否則所有人會共用同一個上限
			services.Configure<ForwardedHeadersOptions>(options =>
			{
				options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
				foreach (var proxy in config.GetSection("ReverseProxy:KnownProxies").Get<string[]>() ?? [])
					options.KnownProxies.Add(IPAddress.Parse(proxy));
			});
			return services;
		}

		private static RateLimitPartition<string> Limit(HttpContext http, int permits, TimeSpan window)
			=> RateLimitPartition.GetSlidingWindowLimiter(http.Connection.RemoteIpAddress?.ToString() ?? "", _ => new SlidingWindowRateLimiterOptions
			{
				PermitLimit = permits,
				Window = window,
				SegmentsPerWindow = 5
			});
	}
}
