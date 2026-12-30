using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Concurrent;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// The logs of the extensions, one for each id. What an extension writes and what the program notices about it have the same stamp.
/// </summary>
/// <param name="loggers">Makes the loggers of the program, or <see langword="null"/> when it has no log.</param>
/// <param name="time">Tells the time, or <see langword="null"/> for that of the computer.</param>
public sealed class ExtensionLogs(ILoggerFactory? loggers = null, TimeProvider? time = null)
{
    private readonly ConcurrentDictionary<string, ExtensionLog> _logs = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the log of an extension.
    /// </summary>
    /// <param name="extensionId">The id of the extension.</param>
    /// <returns>The log, which is the same one for each call.</returns>
    public ExtensionLog For(string extensionId)
        => _logs.GetOrAdd(extensionId, id => new ExtensionLog((loggers ?? NullLoggerFactory.Instance).CreateLogger("Extension " + id), time ?? TimeProvider.System));
}
