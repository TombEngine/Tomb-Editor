using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nickelony.Toolkit.MessageBox;

namespace TombLib.Workbench.Dialogs;

/// <summary>
/// Asks the user one question and returns the answer, without the caller knowing the UI toolkit.
/// </summary>
/// <remarks>
/// <para>
/// The answers are the neutral types of <c>Nickelony.Toolkit.MessageBox</c>, so a view model or a slice can ask and a test can answer
/// without a window. A command never opens a dialog itself (section 7): the view model asks here and then calls the runner.
/// </para>
/// <para>
/// Every member is asynchronous and never blocks the UI thread on a task. A canceled token closes the box as if the user dismissed
/// it and ends the call with an <see cref="OperationCanceledException"/>, which is how a prompt with a time limit closes itself.
/// </para>
/// </remarks>
public interface IMessageBoxService
{
    /// <summary>Shows one of the preset button sets.</summary>
    /// <param name="message">The question or the notice.</param>
    /// <param name="caption">The title of the box, or <see langword="null"/> for none.</param>
    /// <param name="buttons">The preset button set.</param>
    /// <param name="icon">The icon.</param>
    /// <param name="defaultButton">The button Enter answers.</param>
    /// <param name="cancellationToken">Closes the box when canceled.</param>
    /// <returns>The button the user chose, or the dismissal outcome of the set when the box was closed without a choice.</returns>
    Task<MessageBoxOutcome> ShowAsync(
        string message,
        string? caption = null,
        MessageBoxButtons buttons = MessageBoxButtons.OK,
        MessageBoxIcon icon = MessageBoxIcon.None,
        MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.None,
        CancellationToken cancellationToken = default);

    /// <summary>Shows the host's own buttons, whose outcome is a type of the caller's choice such as <c>Save</c>, <c>Discard</c> or <c>Keep</c>.</summary>
    /// <typeparam name="TOutcome">The outcome type, usually an enum.</typeparam>
    /// <param name="message">The question or the notice.</param>
    /// <param name="caption">The title of the box, or <see langword="null"/> for none.</param>
    /// <param name="icon">The icon.</param>
    /// <param name="buttons">The buttons, in order; one may carry the cancel role so Escape answers it.</param>
    /// <param name="cancellationToken">Closes the box when canceled.</param>
    /// <returns>The outcome of the chosen button, or of the cancel button when the box was closed without a choice.</returns>
    Task<TOutcome> ShowAsync<TOutcome>(
        string message,
        string? caption,
        MessageBoxIcon icon,
        IReadOnlyList<MessageBoxButton<TOutcome>> buttons,
        CancellationToken cancellationToken = default)
        where TOutcome : struct;

    /// <summary>Asks for one line of text.</summary>
    /// <param name="message">The prompt.</param>
    /// <param name="caption">The title of the box, or <see langword="null"/> for none.</param>
    /// <param name="prompt">The initial text, placeholder and validation, or <see langword="null"/> for none.</param>
    /// <param name="icon">The icon.</param>
    /// <param name="cancellationToken">Closes the box when canceled.</param>
    /// <returns>The text when the user accepted, or a cancellation.</returns>
    Task<MessageBoxPromptResult> PromptAsync(
        string message,
        string? caption = null,
        MessageBoxPromptOptions? prompt = null,
        MessageBoxIcon icon = MessageBoxIcon.Question,
        CancellationToken cancellationToken = default);
}
