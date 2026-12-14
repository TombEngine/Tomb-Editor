using System;
using System.Threading;
using Microsoft.Extensions.Logging;

namespace TombLib.Workbench.Keys;

/// <summary>
/// A logger that passes everything on to another logger and remembers the last warning, so the reason that the key service logs for a reload it refuses can be shown to the user.
/// </summary>
internal sealed class ServiceWarningLog : ILogger
{
    private readonly ILogger? _inner;

    private string? _lastWarning;

    /// <summary>
    /// Creates the log.
    /// </summary>
    /// <param name="inner">The logger that receives every entry, or <see langword="null"/> for none.</param>
    public ServiceWarningLog(ILogger? inner)
    {
        _inner = inner;
    }

    /// <summary>Gets the text of the last warning since <see cref="Clear"/>, or <see langword="null"/> when there was none.</summary>
    public string? LastWarning => Volatile.Read(ref _lastWarning);

    /// <summary>Forgets the last warning.</summary>
    public void Clear()
        => Volatile.Write(ref _lastWarning, null);

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        => _inner?.BeginScope(state);

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel)
        => true;

    /// <inheritdoc/>
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (logLevel is LogLevel.Warning)
            Volatile.Write(ref _lastWarning, formatter(state, exception));

        if (_inner is not null && _inner.IsEnabled(logLevel))
            _inner.Log(logLevel, eventId, state, exception, formatter);
    }
}
