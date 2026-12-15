using Microsoft.Extensions.Logging;

namespace TombLib.Theming.Wpf.Tests;

/// <summary>
/// A logger that counts the warnings and the errors that it receives.
/// </summary>
internal sealed class RecordingLogger : ILogger
{
    private int _warnings;
    private int _errors;

    /// <summary>
    /// Gets the number of warnings.
    /// </summary>
    public int Warnings
        => Volatile.Read(ref _warnings);

    /// <summary>
    /// Gets the number of errors.
    /// </summary>
    public int Errors
        => Volatile.Read(ref _errors);

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
        => null;

    public bool IsEnabled(LogLevel logLevel)
        => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (logLevel == LogLevel.Warning)
            Interlocked.Increment(ref _warnings);

        if (logLevel == LogLevel.Error)
            Interlocked.Increment(ref _errors);
    }
}
