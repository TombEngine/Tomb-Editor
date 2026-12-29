using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Extensions;

/// <summary>
/// Asks the user in a window with the look of the program and the name of the extension in its title.
/// Only the program implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// <para>
/// The windows come one at a time, also those of several extensions: a question waits until the one before it is answered. The user can do nothing else in the program meanwhile, so ask in answer to something that
/// the user did, such as a command. What the user only has to know belongs into <see cref="IExtensionMessages"/>, which holds nobody up.
/// </para>
/// <para>
/// A question never opens over a window that the program itself waits with, such as the options or the progress of a build. It is refused then with <see cref="RefusalKind.Busy"/>, as it is before
/// <see cref="IProgram.Ready"/>. The one exception is a <see cref="ButtonOption"/>: what it asks while it runs opens over the options that it stands in.
/// </para>
/// </remarks>
/// <example>
/// A command that asks where to write, and before it replaces what is there:
/// <code>
/// QuestionOutcome file = await questions.AskAsync(new FileQuestion("Export the rooms", FileOptionKind.Folder), run.CancellationToken);
///
/// if (file.Answer is not { } folder)
///     return;
///
/// QuestionOutcome existing = await questions.AskAsync(new AnswerQuestion("The folder has an older export.", [new("replace", "Replace it"), new("keep", "Keep both")]), run.CancellationToken);
///
/// if (existing.Answer == "replace")
///     Directory.Delete(folder, recursive: true);
/// </code>
/// </example>
public interface IExtensionQuestions
{
    /// <summary>
    /// Asks a question. It can be called on any thread.
    /// </summary>
    /// <param name="question">
    /// The question: a <see cref="MessageQuestion"/>, an <see cref="AnswerQuestion"/>, a <see cref="TextQuestion"/>, a <see cref="ChoiceQuestion"/> or a <see cref="FileQuestion"/>.
    /// </param>
    /// <param name="cancellationToken">Takes the question back: its window closes. The end of the program does the same.</param>
    /// <returns>
    /// <see cref="OutcomeKind.Done"/> with the answer, or <see cref="OutcomeKind.Refused"/>: with <see cref="RefusalKind.Declined"/> when the user closed the window without an answer, and with
    /// <see cref="RefusalKind.Busy"/> when the user was not asked.
    /// </returns>
    /// <exception cref="ArgumentException">The question has no text, or its answers cannot be told apart.</exception>
    /// <exception cref="OperationCanceledException">The question was taken back, or the program ends.</exception>
    Task<QuestionOutcome> AskAsync(Question question, CancellationToken cancellationToken = default);
}

/// <summary>
/// What became of a question.
/// </summary>
/// <param name="Kind">How it ended.</param>
public sealed record QuestionOutcome(OutcomeKind Kind) : Outcome(Kind)
{
    /// <summary>
    /// Gets the answer: the value of the chosen answer, the text, or the full path of the file or the folder. It is <see langword="null"/> when there is none, and also after a <see cref="MessageQuestion"/>.
    /// </summary>
    public string? Answer { get; init; }
}
