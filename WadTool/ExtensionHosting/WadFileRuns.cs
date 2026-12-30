#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using NLog;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Interop;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Threading;
using WadTool.Extensions;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Runs the work of extensions with files, on the UI thread and only while nothing else of WadTool goes on, and says how it ended.
/// </summary>
/// <param name="activity">Knows what WadTool is in the middle of.</param>
/// <param name="text">The texts of WadTool.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
public sealed class WadFileRuns(IProgramActivity activity, ILocalizationService text, IUiDispatcher? dispatcher = null)
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>Checks a path before the work begins.</summary>
    /// <param name="file">The path.</param>
    /// <exception cref="ArgumentException">It is not a full path.</exception>
    public static void CheckPath(string file)
    {
        if (!Path.IsPathFullyQualified(file))
            throw new ArgumentException($"\"{file}\" is not a full path.", nameof(file));
    }

    /// <summary>Runs work.</summary>
    /// <param name="work">The work.</param>
    /// <param name="cancellationToken">Cancels work that has not begun.</param>
    /// <returns>How it ended. Work that throws has failed.</returns>
    public Task<WadFileOutcome> RunAsync(Func<WadFileOutcome> work, CancellationToken cancellationToken)
        => dispatcher.RunOnUiThreadAsync(() => Run(work), cancellationToken);

    /// <summary>Makes the outcome of work that was not done.</summary>
    /// <param name="kind">The reason for the extension.</param>
    /// <param name="key">The name of the text for the user.</param>
    /// <returns>The outcome.</returns>
    public WadFileOutcome Refuse(RefusalKind kind, string key)
        => new(OutcomeKind.Refused) { Refusal = kind, Reason = text["~WadToolCommands." + key] };

    /// <summary>Makes the outcome of an operation of the main window that did not have to ask for a file.</summary>
    /// <param name="end">How the operation ended.</param>
    /// <returns>The outcome.</returns>
    public WadFileOutcome GetOutcome(CommandEnd end)
        => end.IsDone ? new WadFileOutcome(OutcomeKind.Done)
            : end == CommandEnd.Cancelled ? Refuse(RefusalKind.Declined, "ExtensionFileDeclined")
            : Fail(end.Reason);

    private static WadFileOutcome Fail(string? reason)
        => new(OutcomeKind.Refused) { Refusal = RefusalKind.Failed, Reason = reason };

    private WadFileOutcome Run(Func<WadFileOutcome> work)
    {
        if (ComponentDispatcher.IsThreadModal)
            return Refuse(RefusalKind.Busy, "ExtensionEditWindowOpen");

        if (activity.GetBusyReason() is { } busy)
            return new WadFileOutcome(OutcomeKind.Refused) { Refusal = RefusalKind.Busy, Reason = busy };

        try
        {
            return work();
        }
        catch (Exception exception)
        {
            s_logger.Warn(exception, "The work of an extension with a file failed.");

            return Fail(exception.Message);
        }
    }
}
