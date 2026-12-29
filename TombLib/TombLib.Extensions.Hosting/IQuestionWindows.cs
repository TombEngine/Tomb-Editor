using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Shows the questions of the extensions (<see cref="IExtensionQuestions"/>) in the windows of a program. All members are called on the UI thread, for one question at a time.
/// </summary>
public interface IQuestionWindows
{
    /// <summary>
    /// Gets the window of the program that waits for the user, such as the options.
    /// </summary>
    /// <returns>The window, or <see langword="null"/> when none waits.</returns>
    object? GetWaitingWindow();

    /// <summary>
    /// Gets why no question can be shown now, such as a window of the program that waits for the user.
    /// </summary>
    /// <param name="window">The window in which the user started what asks (<see cref="GetWaitingWindow"/>), which is no reason while the user can work in it and does not count once it is closed, or <see langword="null"/>.</param>
    /// <returns>The reason in the language of the user, or <see langword="null"/> when a question can be shown.</returns>
    string? GetBusyReason(object? window);

    /// <summary>
    /// Shows a question and waits for the user.
    /// </summary>
    /// <param name="title">The title of the window.</param>
    /// <param name="question">The question.</param>
    /// <param name="window">The window over which it is shown, or <see langword="null"/> for the main window, which also takes the place of a closed one.</param>
    /// <param name="cancellationToken">Closes the window.</param>
    /// <returns>The answer as <see cref="QuestionOutcome.Answer"/> has it, an empty text for a <see cref="MessageQuestion"/>, or <see langword="null"/> when the user gave none.</returns>
    /// <exception cref="System.OperationCanceledException">The window was closed by the token.</exception>
    Task<string?> ShowAsync(string title, Question question, object? window, CancellationToken cancellationToken);
}
