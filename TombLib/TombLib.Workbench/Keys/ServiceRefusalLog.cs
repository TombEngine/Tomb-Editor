using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.Extensions.Logging;

namespace TombLib.Workbench.Keys;

/// <summary>
/// A logger that passes everything on to another logger and remembers the reason of the last refusal of a reload that the key service logs, so the reason can be shown to the user in the form that the
/// start gives it. Only that event is kept: any other warning of the service (a layout change that was not applied, an unknown command) is no reason for a refused file.
/// </summary>
internal sealed class ServiceRefusalLog : ILogger
{
    // The event id that the key service gives the warning "the reloaded overrides were refused" (OverridesRefused).
    private const int OverridesRefusedEventId = 4009;
    private const string ReasonName = "Reason";

    private readonly ILogger? _inner;

    private string? _lastReason;

    /// <summary>
    /// Creates the log.
    /// </summary>
    /// <param name="inner">The logger that receives every entry, or <see langword="null"/> for none.</param>
    public ServiceRefusalLog(ILogger? inner)
    {
        _inner = inner;
    }

    /// <summary>Gets the reason of the last refusal since <see cref="Clear"/>, or <see langword="null"/> when there was none.</summary>
    public string? LastReason => Volatile.Read(ref _lastReason);

    /// <summary>Forgets the last refusal.</summary>
    public void Clear()
        => Volatile.Write(ref _lastReason, null);

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        => _inner?.BeginScope(state);

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel)
        => logLevel is not LogLevel.None;

    /// <inheritdoc/>
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (eventId.Id == OverridesRefusedEventId && TryGetReason(state, out string? reason))
            Volatile.Write(ref _lastReason, reason);

        if (_inner is not null && _inner.IsEnabled(logLevel))
            _inner.Log(logLevel, eventId, state, exception, formatter);
    }

    private static bool TryGetReason<TState>(TState state, out string? reason)
    {
        if (state is IEnumerable<KeyValuePair<string, object?>> values)
        {
            foreach (KeyValuePair<string, object?> value in values)
            {
                if (string.Equals(value.Key, ReasonName, StringComparison.Ordinal) && value.Value is string text)
                {
                    reason = text;
                    return true;
                }
            }
        }

        reason = null;
        return false;
    }
}
