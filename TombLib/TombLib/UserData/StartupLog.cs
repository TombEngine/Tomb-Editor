#nullable enable

using NLog;
using System;
using System.Collections.Generic;

namespace TombLib.Utils;

/// <summary>
/// Writes warnings that can happen before the log is configured. Until <see cref="End"/> they are kept for the program, which hands them to <see cref="Logging"/>;
/// afterwards they are logged at once.
/// </summary>
/// <param name="logger">The logger of the class that warns.</param>
/// <param name="events">Receives the warnings of the start, or <see langword="null"/> to log them at once.</param>
public sealed class StartupLog(Logger logger, ICollection<LogEventInfo>? events)
{
    private readonly object _gate = new();
    private ICollection<LogEventInfo>? _events = events;

    /// <summary>Stops collecting the warnings, once the log is configured and the collection was handed to it.</summary>
    public void End()
    {
        lock (_gate)
            _events = null;
    }

    /// <summary>Writes a warning.</summary>
    /// <param name="exception">The cause, or <see langword="null"/>.</param>
    /// <param name="message">The message, with numbered places such as <c>{0}</c>.</param>
    /// <param name="arguments">The values of the places.</param>
    public void Warn(Exception? exception, string message, params object?[] arguments)
    {
        ICollection<LogEventInfo>? events;

        lock (_gate)
            events = _events;

        if (events is null)
            logger.Warn(exception, message, arguments);
        else
            events.Add(new LogEventInfo(LogLevel.Warn, logger.Name, null, message, arguments, exception));
    }
}
