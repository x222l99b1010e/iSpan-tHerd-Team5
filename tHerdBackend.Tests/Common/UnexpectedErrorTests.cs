using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using tHerdBackend.SharedApi.Infrastructure;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.Common
{
	/// <summary>沒有預期到的錯誤：程式錯誤要記錄，客人取消的不記，回應的格式都一樣</summary>
	public class UnexpectedErrorTests
	{
		[Fact]
		public async Task 程式錯誤回500並記成錯誤()
		{
			foreach (var error in new Exception[] { new ArgumentException("x"), new KeyNotFoundException(), new InvalidOperationException() })
			{
				var (status, message, logs) = await RunAsync(error);

				Assert.Equal(StatusCodes.Status500InternalServerError, status);
				Assert.Equal("系統發生錯誤，請稍後再試", message);
				Assert.Equal([LogLevel.Error], logs);
			}
		}

		[Fact]
		public async Task 會員資料不在時回401()
		{
			var (status, message, logs) = await RunAsync(new UnauthorizedAccessException("請先登入"));

			Assert.Equal(StatusCodes.Status401Unauthorized, status);
			Assert.Equal("請先登入", message);
			Assert.Empty(logs);
		}

		[Fact]
		public async Task 客人取消的請求不算錯誤()
		{
			var (status, message, logs) = await RunAsync(new OperationCanceledException(), isAborted: true);

			Assert.Equal(StatusCodes.Status499ClientClosedRequest, status);
			Assert.Null(message);
			Assert.DoesNotContain(LogLevel.Error, logs);
		}

		private static async Task<(int Status, string? Message, List<LogLevel> Logs)> RunAsync(Exception error, bool isAborted = false)
		{
			var logger = new LogRecorder<UnexpectedErrorMiddleware>();
			using var body = new MemoryStream();
			var context = new DefaultHttpContext { RequestAborted = new CancellationToken(isAborted) };
			context.Response.Body = body;

			await new UnexpectedErrorMiddleware(_ => throw error, logger).InvokeAsync(context);

			var text = body.ToArray();
			return (context.Response.StatusCode, text.Length == 0 ? null : JsonDocument.Parse(text).RootElement.GetProperty("message").GetString(), logger.Levels);
		}
	}
}
