using Microsoft.Extensions.Logging;

namespace tHerdBackend.Tests.Support
{
	/// <summary>記下寫進紀錄檔的層級</summary>
	public sealed class LogRecorder<T> : ILogger<T>
	{
		public List<LogLevel> Levels { get; } = [];

		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
		public bool IsEnabled(LogLevel logLevel) => true;
		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => Levels.Add(logLevel);
	}
}
