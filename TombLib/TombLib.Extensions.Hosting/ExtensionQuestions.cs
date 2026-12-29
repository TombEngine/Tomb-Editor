using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Threading;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Asks the questions of all extensions, one after the other.
/// </summary>
/// <param name="program">Takes the questions back when the program ends.</param>
/// <param name="runs">Knows in which window the user started what asks.</param>
/// <param name="windows">Shows them, or <see langword="null"/> when the program has no windows.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> when the program has none.</param>
public sealed class ExtensionQuestions(IProgram program, ExtensionRuns runs, IQuestionWindows? windows = null, IUiDispatcher? dispatcher = null)
{
    /// <summary>The most answers that have a button each.</summary>
    public const int MaximumAnswers = 4;

    private readonly SemaphoreSlim _turn = new(1, 1);

    /// <summary>
    /// Gets what one extension asks with.
    /// </summary>
    /// <param name="extensionName">The name of the extension, which is the title of its questions.</param>
    /// <returns>The service.</returns>
    public IExtensionQuestions For(string extensionName)
        => new Asker(this, extensionName);

    private async Task<QuestionOutcome> AskAsync(string title, Question question, CancellationToken cancellationToken)
    {
        if (windows is null)
            return new QuestionOutcome(OutcomeKind.Refused) { Reason = "The program shows no windows.", Refusal = RefusalKind.NotPossible };

        // The button of an option runs for the window that it stands in, so its questions may come over that one.
        object? window = runs.Current?.Owner;

        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, program.CancellationToken);
        CancellationToken token = cancellation.Token;

        await _turn.WaitAsync(token).ConfigureAwait(false);

        try
        {
            return await (await dispatcher.RunOnUiThreadAsync(() => dispatcher.CallWithNormalPriority(() => ShowAsync(windows, title, question, window, token)), token).ConfigureAwait(false)).ConfigureAwait(false);
        }
        finally
        {
            _turn.Release();
        }
    }

    private static async Task<QuestionOutcome> ShowAsync(IQuestionWindows windows, string title, Question question, object? window, CancellationToken cancellationToken)
    {
        if (windows.GetBusyReason(window) is { } reason)
            return new QuestionOutcome(OutcomeKind.Refused) { Reason = reason, Refusal = RefusalKind.Busy };

        string? answer = await windows.ShowAsync(title, question, window, cancellationToken);

        return answer is null
            ? new QuestionOutcome(OutcomeKind.Refused) { Refusal = RefusalKind.Declined }
            : new QuestionOutcome(OutcomeKind.Done) { Answer = question is MessageQuestion ? null : answer };
    }

    private static void Check(Question question)
    {
        ArgumentNullException.ThrowIfNull(question);
        ArgumentException.ThrowIfNullOrWhiteSpace(question.Text);

        switch (question)
        {
            case AnswerQuestion item:
                CheckChoices(item.Answers, item.Suggested);

                if (item.Answers.Count > MaximumAnswers)
                    throw new ArgumentException($"A question can have {MaximumAnswers} answers. A {nameof(ChoiceQuestion)} can have more.", nameof(question));

                break;

            case ChoiceQuestion item:
                CheckChoices(item.Choices, item.Suggested);
                break;
        }
    }

    private static void CheckChoices(IReadOnlyList<OptionChoice> choices, string? suggested)
    {
        if (choices.Count == 0 || choices.Any(static choice => string.IsNullOrWhiteSpace(choice.Title)))
            throw new ArgumentException("A question needs answers, and each of them a title.", nameof(choices));

        if (choices.DistinctBy(static choice => choice.Value).Count() < choices.Count)
            throw new ArgumentException("Two answers of a question have the same value.", nameof(choices));

        if (suggested is not null && choices.All(choice => choice.Value != suggested))
            throw new ArgumentException($"The question suggests \"{suggested}\", which is none of its answers.", nameof(suggested));
    }

    private sealed class Asker(ExtensionQuestions all, string extensionName) : IExtensionQuestions
    {
        public Task<QuestionOutcome> AskAsync(Question question, CancellationToken cancellationToken = default)
        {
            Check(question);

            return all.AskAsync(extensionName, question, cancellationToken);
        }
    }
}
