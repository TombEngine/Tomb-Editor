#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.LevelFiles;

/// <summary>
/// Keeps what a loader tells about a level, beside the window that shows it.
/// </summary>
/// <param name="window">Shows the lines, and asks the user for another file in place of one that cannot be loaded.</param>
/// <param name="asks">Whether the user is asked. A file that cannot be loaded is only told of otherwise.</param>
internal sealed class LoadReporter(IProgressReporter window, bool asks = true) : IProgressReporter
{
    // A loader reads the files of a level on several threads.
    private readonly List<string> _warnings = [];

    /// <summary>Gives the level what was told about it (<see cref="Level.LoadWarnings"/>).</summary>
    /// <param name="level">The level that was read.</param>
    public void AddTo(Level level)
    {
        lock (_warnings)
            level.LoadWarnings = [.. _warnings.Where(warning => warning != level.RepairMessage)];
    }

    public void ReportWarn(string message)
    {
        Add(message);
        window.ReportWarn(message);
    }

    public void ReportInfo(string message)
        => window.ReportInfo(message);

    public void ReportProgress(float progress, string message)
        => window.ReportProgress(progress, message);

    public void RaiseDialog(IDialogDescription description)
    {
        if (asks)
            window.RaiseDialog(description);

        // The user can have chosen another file.
        if (!UnloadableResource.IsLoaded(description))
        {
            if (asks)
                Add(UnloadableResource.Describe(description));
            else
                ReportWarn(UnloadableResource.Describe(description));
        }
    }

    private void Add(string warning)
    {
        lock (_warnings)
            _warnings.Add(warning);
    }
}
