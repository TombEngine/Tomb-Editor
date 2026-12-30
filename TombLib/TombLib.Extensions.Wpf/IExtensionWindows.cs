using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Extensions.Wpf;

/// <summary>
/// Opens windows of the extension with the look of the program. They belong to its main window: they stay in front of it and are minimized with it.
/// Only the program implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// <para>What <see cref="IExtensionPanels"/> says about the content of a panel is true of the content of a window too. A simple question needs no window of its own: <see cref="IExtensionQuestions"/> asks it.</para>
/// <para>The keys of the program do not work in a window of an extension.</para>
/// </remarks>
/// <example>
/// A generator that shows a preview while the user chooses, and then does its work in one step:
/// <code>
/// private async Task GenerateAsync(CommandRun run)
/// {
///     var settings = new CaveSettings();
///     var window = new ExtensionWindow("cave", "Make a cave", opened =&gt; new CaveView(settings, accept: () =&gt; opened.Close(isAccepted: true))) { Size = new Size(700, 500) };
///
///     if (await windows.ShowDialogAsync(window, run.CancellationToken) is { Kind: OutcomeKind.Done })
///         await BuildAsync(settings, run);
/// }
/// </code>
/// </example>
[Experimental(ExperimentalTypes.Panels)]
public interface IExtensionWindows
{
    /// <summary>
    /// Opens a window beside the main window, in which the user goes on working. When the extension has a window of the same name open, that one comes to the front instead. It can be called on any thread.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <param name="cancellationToken">Gives up as long as the window is not open. It does not close the window later.</param>
    /// <returns>
    /// <see cref="OutcomeKind.Done"/> when the window is open, <see cref="OutcomeKind.Unchanged"/> when it was open before, or <see cref="OutcomeKind.Refused"/>: with <see cref="RefusalKind.Busy"/> before
    /// <see cref="IProgram.Ready"/> and while the program waits with a window, and with <see cref="RefusalKind.Failed"/> when the content could not be made.
    /// </returns>
    /// <exception cref="ArgumentException">The name is not valid, the title is empty, or the size is no positive number.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled, or the program ends.</exception>
    Task<ShowOutcome> ShowAsync(ExtensionWindow window, CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens a window that the user has to close before anything else, and waits for that. It takes turns with the questions of the extensions (<see cref="IExtensionQuestions"/>), and it is refused when they are. It can be
    /// called on any thread.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <param name="cancellationToken">Closes the window. The end of the program does the same.</param>
    /// <returns>
    /// <see cref="OutcomeKind.Done"/> when the window was closed as accepted (<see cref="OpenWindow.Close"/>), or <see cref="OutcomeKind.Refused"/>: with <see cref="RefusalKind.Declined"/> when it was closed otherwise, with
    /// <see cref="RefusalKind.Busy"/> when it did not open, and with <see cref="RefusalKind.Failed"/> when the content could not be made.
    /// </returns>
    /// <remarks>
    /// The program refuses commands and edits of the open file as long as the window is open. So read before it opens or while it is open, and edit after it. A window in which the user makes changes one after the other is
    /// one for <see cref="ShowAsync"/>. A question of the extension comes over the window once that is open. One that is asked while <see cref="ExtensionWindow.Create"/> makes the content waits until the window has closed,
    /// so ask it before.
    /// </remarks>
    /// <exception cref="ArgumentException">The name is not valid, the title is empty, or the size is no positive number.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled, or the program ends.</exception>
    Task<ShowOutcome> ShowDialogAsync(ExtensionWindow window, CancellationToken cancellationToken = default);
}
