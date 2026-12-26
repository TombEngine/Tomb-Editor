#nullable enable

using NLog;
using System.Collections.Generic;
using TombEditor.LevelFiles;
using TombLib.Utils;

namespace TombEditor.Commands.LevelFiles;

/// <summary>
/// The progress reporter of an import that asks nobody: it keeps the warnings for the answer, each once, and a file that cannot be loaded is a warning too. The log gets every message.
/// </summary>
internal sealed class ImportWarnings : IProgressReporter
{
    /// <summary>The most warnings that an answer holds. An old level can have one for each of its portals.</summary>
    public const int MaxCount = 100;

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly List<string> _warnings = [];
    private readonly HashSet<string> _seen = [];

    /// <summary>Gives the warnings, in the order in which they came. A last line counts the ones that are left out.</summary>
    /// <returns>The warnings.</returns>
    public IReadOnlyList<string> ToList()
        => _seen.Count > _warnings.Count ? [.. _warnings, $"{_seen.Count - _warnings.Count} more warnings are in the log of Tomb Editor."] : _warnings;

    /// <inheritdoc />
    public void ReportWarn(string message)
    {
        s_logger.Warn(message);

        if (_seen.Add(message) && _warnings.Count < MaxCount)
            _warnings.Add(message);
    }

    /// <inheritdoc />
    public void ReportInfo(string message)
        => s_logger.Info(message);

    /// <inheritdoc />
    public void ReportProgress(float progress, string message)
        => s_logger.Info(progress + " - " + message);

    /// <inheritdoc />
    public void RaiseDialog(IDialogDescription description)
        => ReportWarn(UnloadableResource.Describe(description));
}
