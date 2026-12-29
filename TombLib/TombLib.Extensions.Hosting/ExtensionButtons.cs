using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Threading;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Runs the buttons among the options of the extensions.
/// </summary>
/// <param name="program">Cancels them when the program ends.</param>
/// <param name="runs">Knows which work belongs to an extension.</param>
/// <param name="logs">Takes the buttons that failed.</param>
/// <param name="windows">Knows the window that a button stands in, or <see langword="null"/> when the program has no windows.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> when the program has none.</param>
public sealed class ExtensionButtons(IProgram program, ExtensionRuns runs, ExtensionLogs logs, IQuestionWindows? windows = null, IUiDispatcher? dispatcher = null)
{
    /// <summary>
    /// Runs a button. It does not throw.
    /// </summary>
    /// <param name="extensionId">The id of the extension.</param>
    /// <param name="button">The button.</param>
    /// <param name="values">The values that the options show, by their names.</param>
    /// <param name="cancellationToken">Cancelled when the user cancels it.</param>
    /// <returns>The answer, or <see langword="null"/> when it was cancelled.</returns>
    public async Task<ButtonAnswer?> RunAsync(string extensionId, ButtonOption button, IReadOnlyDictionary<string, object> values, CancellationToken cancellationToken)
    {
        // It is not disposed: work that goes on past the end can still ask its token.
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, program.CancellationToken);
        using ExtensionRun mark = runs.BeginCommand(button.Title, extensionId, owner: windows?.GetWaitingWindow());

        try
        {
            return await dispatcher.CallWithNormalPriority(() => button.RunAsync(new ButtonRun { CancellationToken = cancellation.Token, Values = values }));
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception exception)
        {
            logs.For(extensionId).Fail($"The button \"{button.Title}\" failed.", exception);

            return new ButtonAnswer(exception.Message) { HasFailed = true };
        }
    }
}
