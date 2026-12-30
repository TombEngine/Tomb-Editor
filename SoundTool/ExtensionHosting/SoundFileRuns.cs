#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using SoundTool.Extensions;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Threading;

namespace SoundTool.ExtensionHosting;

/// <summary>
/// Runs the work of extensions with files, on the UI thread and only while no window is open over the main window, and says how it ended.
/// </summary>
/// <param name="activity">Tells whether SoundTool waits for the user in a window.</param>
/// <param name="text">The texts of SoundTool.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
public sealed class SoundFileRuns(IProgramActivity activity, ILocalizationService text, IUiDispatcher? dispatcher = null)
{
    /// <summary>Checks a path before the work begins.</summary>
    /// <param name="path">The path.</param>
    /// <exception cref="ArgumentException">It is not a full path.</exception>
    public static void CheckPath(string path)
    {
        if (!Path.IsPathFullyQualified(path))
            throw new ArgumentException($"\"{path}\" is not a full path.", nameof(path));
    }

    /// <summary>Runs work.</summary>
    /// <param name="work">The work.</param>
    /// <param name="cancellationToken">Cancels work that has not begun.</param>
    /// <returns>How it ended.</returns>
    public Task<SoundFileOutcome> RunAsync(Func<SoundFileOutcome> work, CancellationToken cancellationToken)
        => dispatcher.RunOnUiThreadAsync(() => activity.GetBusyReason() is { } reason ? CreateRefused(RefusalKind.Busy, reason) : work(), cancellationToken);

    /// <summary>Makes the outcome of work that was not done.</summary>
    /// <param name="kind">The reason for the extension.</param>
    /// <param name="key">The name of the text for the user.</param>
    /// <returns>The outcome.</returns>
    public SoundFileOutcome Refuse(RefusalKind kind, string key)
        => CreateRefused(kind, text["~SoundTool." + key]);

    /// <summary>Makes the outcome of an operation of the main window.</summary>
    /// <param name="end">How the operation ended.</param>
    /// <returns>The outcome.</returns>
    public SoundFileOutcome GetOutcome(CommandEnd end)
        => end.IsDone ? new SoundFileOutcome(OutcomeKind.Done)
            : end == CommandEnd.Cancelled ? Refuse(RefusalKind.Declined, "SoundFiles.Declined")
            : CreateRefused(RefusalKind.Failed, end.Reason);

    private static SoundFileOutcome CreateRefused(RefusalKind kind, string? reason)
        => new(OutcomeKind.Refused) { Refusal = kind, Reason = reason };
}
