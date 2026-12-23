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
		/// <summary>會上傳檔案或讓客服處理的</summary>
		public const string Submit = "submit";

		public static IServiceCollection AddRateLimits(this IServiceCollection services, IConfiguration config)
		{
			services.AddRateLimiter(options =>
			{
				options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http => Limit(http, 600, TimeSpan.FromMinutes(1)));
				options.AddPolicy(SignIn, http => Limit(http, 20, TimeSpan.FromMinutes(1)));
				options.AddPolicy(Mail, http => Limit(http, 10, TimeSpan.FromMinutes(10)));
				options.AddPolicy(Submit, http => Limit(http, 10, TimeSpan.FromMinutes(10)));
				options.OnRejected = async (context, ct) =>
				{
					var wait = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var after) ? after : TimeSpan.FromMinutes(1);
					context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
					context.HttpContext.Response.Headers.RetryAfter = Math.Ceiling(wait.TotalSeconds).ToString("0");
					var text = wait.TotalMinutes > 1 ? $"{Math.Ceiling(wait.TotalMinutes):0} 分鐘" : "一分鐘";
					await context.HttpContext.Response.WriteAsJsonAsync(ApiResponse<object>.Fail($"操作太頻繁，請 {text}後再試"), ct);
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
