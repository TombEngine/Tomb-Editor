#nullable enable

using NLog;
using System;
using System.IO;
using System.Threading;
using TombLib.LevelData;

namespace TombEditor.BatchBuild;

/// <summary>
/// Runs a batch list: builds every <c>.prj2</c> entry with a level builder, writes the <see cref="BatchReport"/> and gives the exit code. No window is shown on any path. A level that
/// fails does not stop the others.
/// </summary>
public sealed class BatchRunner
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    private readonly IBatchLevelBuilder _builder;
    private readonly BatchReport _report;

    /// <summary>
    /// Creates a runner.
    /// </summary>
    /// <param name="builder">Builds the levels.</param>
    /// <param name="report">Receives the report.</param>
    public BatchRunner(IBatchLevelBuilder builder, BatchReport report)
    {
        _builder = builder;
        _report = report;
    }

    /// <summary>
    /// Builds the levels of a list.
    /// </summary>
    /// <param name="list">The list.</param>
    /// <param name="cancellationToken">A token that cancels the run; the level that is being built is canceled and the rest is not tried.</param>
    /// <returns>The exit code.</returns>
    public BatchExitCode Run(BatchCompileList list, CancellationToken cancellationToken = default)
    {
        int levelCount = list.Files.Count;

        if (!list.Files.Exists(IsPrj2))
            return Fail(BatchExitCode.InvalidArguments, "The batch list has no .prj2 file.");

        _report.Start(levelCount);

        string? outputFolder = ResolveOutputFolder(list.Location);

        int succeeded = 0, failed = 0, skipped = 0;
        bool canceled = false;

        for (int i = 0; i < levelCount && !canceled; i++)
        {
            int index = i + 1;
            string path = list.Files[i];

            _report.LevelStarted(index, levelCount, path);

            BatchLevelResult result = BuildEntry(path, index, outputFolder, cancellationToken);

            _report.Result(index, result);

            switch (result.Status)
            {
                case BatchLevelStatus.Succeeded:
                    succeeded++;
                    break;
                case BatchLevelStatus.Skipped:
                    skipped++;
                    break;
                case BatchLevelStatus.Canceled:
                    canceled = true;
                    break;
                default:
                    failed++;
                    break;
            }
        }

        BatchExitCode code = canceled ? BatchExitCode.Canceled : failed > 0 ? BatchExitCode.BuildFailed : BatchExitCode.Success;

        _report.End(succeeded, failed, skipped, code);

        return code;
    }

    /// <summary>
    /// Writes the report of a run that cannot start (an error and the last line) and gives the exit code.
    /// </summary>
    /// <param name="code">The exit code.</param>
    /// <param name="message">What went wrong.</param>
    /// <returns><paramref name="code"/>.</returns>
    public BatchExitCode Fail(BatchExitCode code, string message)
    {
        _report.Error(code, message);
        _report.End(0, 0, 0, code);

        return code;
    }

    private static bool IsPrj2(string path)
        => path.EndsWith(".prj2", StringComparison.OrdinalIgnoreCase);

    private BatchLevelResult BuildEntry(string path, int index, string? outputFolder, CancellationToken cancellationToken)
    {
        if (!IsPrj2(path))
            return BatchLevelResult.Skipped(BatchFailure.NotPrj2, "The entry is not a .prj2 file.");

        try
        {
            return _builder.Build(path, outputFolder, new BatchProgressReporter(_report, index), cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return BatchLevelResult.Canceled();
        }
        catch (Exception exception)
        {
            Logger.Error(exception, "The batch build of \"" + path + "\" failed.");

            return BatchLevelResult.Failed(BatchFailure.Unexpected, exception.Message);
        }
    }

    // The custom folder counts when its drive is there; the builder makes the folder itself. A folder on a drive that is missing is reported and ignored (the legacy list behaved the same, silently).
    private string? ResolveOutputFolder(string? location)
    {
        if (string.IsNullOrEmpty(location))
            return null;

        string? root = Path.GetPathRoot(location);

        if (!string.IsNullOrEmpty(root) && Directory.Exists(root))
            return location;

        _report.Warn(0, "The output folder '" + location + "' is not on a drive that exists. The levels are compiled to the folders of their projects.");

        return null;
    }
}
