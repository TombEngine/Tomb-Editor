using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Threading;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Runs the buttons among the options of the extensions. The work of a button goes on when the options are closed, so it is kept here, and the next page of the options joins it.
/// </summary>
/// <param name="program">Cancels them when the program ends.</param>
/// <param name="runs">Knows which work belongs to an extension.</param>
/// <param name="logs">Takes the buttons that failed.</param>
/// <param name="windows">Knows the window that a button stands in, or <see langword="null"/> when the program has no windows.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> when the program has none.</param>
public sealed class ExtensionButtons(IProgram program, ExtensionRuns runs, ExtensionLogs logs, IQuestionWindows? windows = null, IUiDispatcher? dispatcher = null)
{
    private readonly ConcurrentDictionary<(string ExtensionId, string Button), Press> _presses = new();

    /// <summary>
    /// Tells whether the work of a button goes on.
    /// </summary>
    /// <param name="extensionId">The id of the extension.</param>
    /// <param name="button">The button.</param>
    /// <returns><see langword="true"/> while it does. <see cref="RunAsync"/> joins it then.</returns>
    public bool IsRunning(string extensionId, ButtonOption button)
        => _presses.ContainsKey((extensionId, button.Name));

    /// <summary>
    /// Runs a button. While the work of an earlier press goes on it begins nothing and joins that work: it can cancel it, and gives its answer. It does not throw.
    /// </summary>
    /// <param name="extensionId">The id of the extension.</param>
    /// <param name="button">The button.</param>
    /// <param name="values">The values that the options show, by their names.</param>
    /// <param name="cancellationToken">Cancelled when the user cancels it.</param>
    /// <returns>The answer, or <see langword="null"/> when it was cancelled.</returns>
    public async Task<ButtonAnswer?> RunAsync(string extensionId, ButtonOption button, IReadOnlyDictionary<string, object> values, CancellationToken cancellationToken)
    {
        Press press = _presses.GetOrAdd((extensionId, button.Name), _ => new Press(program.CancellationToken));
        using CancellationTokenRegistration registration = cancellationToken.Register(press.Cancellation.Cancel);

        if (press.Run is null)
            _ = WorkAsync(press, extensionId, button, values);
        else if (windows?.GetWaitingWindow() is { } window)
            press.Run.MoveTo(window);

        return await press.Answer.Task;
    }

    private async Task WorkAsync(Press press, string extensionId, ButtonOption button, IReadOnlyDictionary<string, object> values)
    {
        ButtonAnswer? answer;

        using (press.Run = runs.BeginCommand(button.Title, extensionId, owner: windows?.GetWaitingWindow()))
            answer = await GetAnswerAsync(press.Cancellation.Token, extensionId, button, values);

        _ = _presses.TryRemove((extensionId, button.Name), out _);
        press.Answer.SetResult(answer);
    }

    private async Task<ButtonAnswer?> GetAnswerAsync(CancellationToken cancellationToken, string extensionId, ButtonOption button, IReadOnlyDictionary<string, object> values)
    {
        try
        {
            return await dispatcher.CallWithNormalPriority(() => button.RunAsync(new ButtonRun { CancellationToken = cancellationToken, Values = values }));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception exception)
        {
            logs.For(extensionId).Fail($"The button \"{button.Title}\" failed.", exception);

            return new ButtonAnswer(exception.Message) { HasFailed = true };
        }
    }

    /// <summary>
    /// One press of a button, until its work ends.
    /// </summary>
    /// <param name="programToken">Cancelled when the program ends.</param>
    private sealed class Press(CancellationToken programToken)
    {
        /// <summary>Gets what cancels the work. It is not disposed: work that goes on past the end can still ask its token.</summary>
        public CancellationTokenSource Cancellation { get; } = CancellationTokenSource.CreateLinkedTokenSource(programToken);

        /// <summary>Gets the answer for all that wait for it.</summary>
        public TaskCompletionSource<ButtonAnswer?> Answer { get; } = new();

        /// <summary>Gets or sets the run, or <see langword="null"/> before the work begins.</summary>
        public ExtensionRun? Run { get; set; }
    }
}
