#nullable enable

using NLog;
using TombLib.Utils;

namespace TombEditor.BatchBuild;

/// <summary>
/// The progress reporter of a level in batch mode: it writes to the <see cref="BatchReport"/> and never asks the user. A resource that cannot be loaded is reported as a warning and
/// left as it is; the level builder then fails the level with the reason.
/// </summary>
public sealed class BatchProgressReporter : IProgressReporter
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    private readonly BatchReport _report;
    private readonly int _index;

    /// <summary>
    /// Creates a reporter for an entry of the batch list.
    /// </summary>
    /// <param name="report">The report.</param>
    /// <param name="index">The number of the entry, from 1.</param>
    public BatchProgressReporter(BatchReport report, int index)
    {
        _report = report;
        _index = index;
    }

    /// <inheritdoc/>
    public void ReportWarn(string message)
    {
        Logger.Warn(message);
        _report.Warn(_index, message);
    }

    /// <inheritdoc/>
    public void ReportInfo(string message)
    {
        Logger.Info(message);
        _report.Info(_index, message);
    }

    /// <inheritdoc/>
    public void ReportProgress(float progress, string message)
    {
        Logger.Info(progress + " - " + message);
        _report.Progress(_index, progress, message);
    }

    /// <inheritdoc/>
    public void RaiseDialog(IDialogDescription description)
    {
        string message = description switch
        {
            DialogDescriptonTextureUnloadable texture => $"The texture '{texture.Texture.Path}' could not be loaded: {texture.Texture.LoadException?.Message}",
            DialogDescriptonWadUnloadable wad => $"The wad '{wad.Wad.Path}' could not be loaded: {wad.Wad.LoadException?.Message}",
            DialogDescriptonSoundsCatalogUnloadable sounds => $"The sound catalog '{sounds.Sounds.Path}' could not be loaded: {sounds.Sounds.LoadException?.Message}",
            _ => "A resource of the level could not be loaded."
        };

        Logger.Warn(message);
        _report.Warn(_index, message);
    }
}
