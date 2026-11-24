using Microsoft.Extensions.Logging;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// A logger provider that keeps what was logged, so a test checks that a warning was written and what it names.
/// </summary>
internal sealed class CapturingLoggerProvider : ILoggerProvider
{
	private readonly List<(LogLevel Level, string Message)> _entries = [];

	/// <summary>Gets what was logged, in order.</summary>
	public IReadOnlyList<(LogLevel Level, string Message)> Entries
	{
		get
		{
			lock (_entries)
				return [.. _entries];
		}
	}

	/// <inheritdoc/>
	public ILogger CreateLogger(string categoryName)
		=> new CapturingLogger(this);

	/// <inheritdoc/>
	public void Dispose()
	{
	}

	private sealed class CapturingLogger(CapturingLoggerProvider owner) : ILogger
	{
		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull
			=> null;

		public bool IsEnabled(LogLevel logLevel)
			=> true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			lock (owner._entries)
				owner._entries.Add((logLevel, formatter(state, exception)));
		}
	}
}
