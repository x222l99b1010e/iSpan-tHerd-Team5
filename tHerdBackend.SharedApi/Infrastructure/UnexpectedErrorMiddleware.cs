using tHerdBackend.Core.ValueObjects;

namespace tHerdBackend.SharedApi.Infrastructure
{
	/// <summary>
	/// 沒有預期到的錯誤：原因只寫進紀錄檔，回應和其他 API 一樣是 ApiResponse。
	/// 要給客人看的訊息用 UserFacingException，由 UserFacingExceptionFilter 處理
	/// </summary>
	public class UnexpectedErrorMiddleware
	{
		private readonly RequestDelegate _next;
		private readonly ILogger<UnexpectedErrorMiddleware> _logger;

		public UnexpectedErrorMiddleware(RequestDelegate next, ILogger<UnexpectedErrorMiddleware> logger)
		{
			_next = next;
			_logger = logger;
		}

		public async Task InvokeAsync(HttpContext context)
		{
			try
			{
				await _next(context);
			}
			// 客人關掉頁面或改查別的，進行中的查詢會跟著取消，不是程式錯誤
			catch (Exception error) when (context.RequestAborted.IsCancellationRequested)
			{
				_logger.LogDebug(error, "請求已經取消：{Path}", context.Request.Path);
				if (!context.Response.HasStarted) context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
			}
			// 憑證有效，但會員資料已經不在
			catch (UnauthorizedAccessException error) when (!context.Response.HasStarted)
			{
				await RespondAsync(context, StatusCodes.Status401Unauthorized, error.Message);
			}
			// 已經開始回應時改不了狀態碼，往外丟，由伺服器記錄並中斷連線
			catch (Exception error) when (!context.Response.HasStarted)
			{
				_logger.LogError(error, "沒有預期到的錯誤：{Method} {Path}", context.Request.Method, context.Request.Path);
				await RespondAsync(context, StatusCodes.Status500InternalServerError, "系統發生錯誤，請稍後再試");
			}
		}

		private static Task RespondAsync(HttpContext context, int status, string message)
		{
			context.Response.StatusCode = status;
			return context.Response.WriteAsJsonAsync(ApiResponse<object>.Fail(message));
		}
	}
}
