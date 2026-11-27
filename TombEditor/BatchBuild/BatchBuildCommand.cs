#nullable enable

using NLog;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using TombLib.LevelData;

namespace TombEditor.BatchBuild;

/// <summary>
/// The batch mode of Tomb Editor: a command line whose first argument is a batch list <c>.xml</c> file (written with <see cref="BatchCompileList"/>). Every level of the list is built
/// without a window, the <see cref="BatchReport"/> goes to the standard output, and the process ends with a <see cref="BatchExitCode"/>.
/// </summary>
public static class BatchBuildCommand
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Finds the batch list in the command line.
    /// </summary>
    /// <param name="args">The arguments of the process.</param>
    /// <returns>The first argument when it names an <c>.xml</c> file; otherwise <see langword="null"/>, which is not batch mode.</returns>
    public static string? FindListFile(string[] args)
        => args.Length > 0 && args[0].EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ? args[0] : null;

    /// <summary>
    /// Runs the batch list and deletes the list file when the run finished (the legacy behaviour: no trace of the list is left; a list that cannot be read, and a run that was
    /// canceled or broke off, keep the file).
    /// </summary>
    /// <param name="listFile">The batch list file.</param>
    /// <param name="report">Receives the report.</param>
    /// <param name="builder">Builds the levels.</param>
    /// <param name="pumpDispatcher">Whether the levels are built on another thread while this thread keeps the dispatcher of the application alive, as the build dialog of the level editor does.</param>
    /// <returns>The exit code of the process.</returns>
    public static BatchExitCode Run(string listFile, BatchReport report, IBatchLevelBuilder builder, bool pumpDispatcher)
    {
        var runner = new BatchRunner(builder, report);

        if (!TryReadList(listFile, out BatchCompileList? list, out string error))
            return runner.Fail(BatchExitCode.InvalidArguments, error);

        BatchExitCode code;

        try
        {
            code = pumpDispatcher ? RunOnWorkerThread(() => runner.Run(list)) : runner.Run(list);
        }
        catch (Exception exception)
        {
            Logger.Error(exception, "The batch build failed.");

            return runner.Fail(BatchExitCode.UnexpectedError, exception.Message);
        }

        if (code is BatchExitCode.Success or BatchExitCode.BuildFailed)
            DeleteListFile(listFile);

        return code;
    }

    private static bool TryReadList(string listFile, out BatchCompileList list, out string error)
    {
        list = new BatchCompileList();
        error = string.Empty;

        if (!File.Exists(listFile))
        {
            error = "The batch list '" + listFile + "' does not exist.";

            return false;
        }

        try
        {
            list = BatchCompileList.ReadFromXml(listFile) ?? new BatchCompileList();
        }
        catch (Exception exception)
        {
            Logger.Error(exception, "The batch list \"" + listFile + "\" cannot be read.");
            error = "The batch list '" + listFile + "' cannot be read: " + exception.Message;

            return false;
        }

        return true;
    }

    private static void DeleteListFile(string listFile)
    {
        try
        {
            File.Delete(listFile);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Logger.Warn(exception, "The batch list \"" + listFile + "\" could not be deleted.");
        }
    }

    // The levels are built on a worker thread, like the build dialog does, while this thread (the one that owns the application dispatcher) keeps its messages flowing.
    private static BatchExitCode RunOnWorkerThread(Func<BatchExitCode> work)
    {
        var dispatcher = Dispatcher.CurrentDispatcher;
        var frame = new DispatcherFrame();
        Task<BatchExitCode> task = Task.Run(work);

        _ = task.ContinueWith(_ => dispatcher.BeginInvoke(() => frame.Continue = false), TaskScheduler.Default);

        Dispatcher.PushFrame(frame);

        return task.GetAwaiter().GetResult();
    }
}
