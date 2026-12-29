using Microsoft.Extensions.Logging;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// The log of a program in the memory, with the stamp of each entry.
/// </summary>
internal sealed class RecordedLog : ILoggerFactory
{
    public List<(string Stamp, LogLevel Level, string Text, Exception? Exception)> Entries { get; } = [];

    public ILogger CreateLogger(string categoryName)
        => new Logger(this, categoryName);

    public void AddProvider(ILoggerProvider provider)
    { }

    public void Dispose()
    { }

    private sealed class Logger(RecordedLog log, string stamp) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
            => null;

        public bool IsEnabled(LogLevel logLevel)
            => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (log.Entries)
                log.Entries.Add((stamp, logLevel, formatter(state, exception), exception));
        }
    }
}
