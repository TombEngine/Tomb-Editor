using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Concurrent;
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

    // The windows of the extensions that wait for the user, by the id of the extension.
    private readonly ConcurrentDictionary<string, object> _ownWindows = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets what one extension asks with.
    /// </summary>
    /// <param name="extension">The extension, whose name is the title of its questions.</param>
    /// <returns>The service.</returns>
    public IExtensionQuestions For(ExtensionManifest extension)
        => new Asker(this, extension);

    /// <summary>
    /// Shows something that the user has to close before anything else, when it is its turn and no window of the program waits for the user.
    /// </summary>
    /// <typeparam name="T">The type of the outcome.</typeparam>
    /// <param name="extension">The extension.</param>
    /// <param name="showAsync">Shows it, on the UI thread, over the window that it gets, or over the main window for <see langword="null"/>. The token is cancelled with the program too.</param>
    /// <param name="refuse">Makes the outcome for a reason to refuse.</param>
    /// <param name="cancellationToken">Gives up.</param>
    /// <returns>The outcome.</returns>
    /// <exception cref="OperationCanceledException">The token was cancelled, or the program ends.</exception>
    /// <remarks>A question that an extension asks while a window of its own waits comes over that window at once, because its turn would come only after it.</remarks>
    public async Task<T> ShowInTurnAsync<T>(ExtensionManifest extension, Func<object?, CancellationToken, Task<T>> showAsync, Func<RefusalKind, string, T> refuse, CancellationToken cancellationToken)
    {
        if (windows is null)
            return refuse(RefusalKind.NotPossible, "The program shows no windows.");

        // The button of an option runs for the window that it stands in, so its questions may come over that one. A window of the extension itself is in front of it.
        object? ownWindow = _ownWindows.GetValueOrDefault(extension.Id);
        object? window = ownWindow ?? runs.Current?.Owner;

        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, program.CancellationToken);
        CancellationToken token = cancellation.Token;

        if (ownWindow is null)
            await _turn.WaitAsync(token).ConfigureAwait(false);

        try
        {
            return await (await dispatcher.RunOnUiThreadAsync(() => dispatcher.CallWithNormalPriority(ShowAsync), token).ConfigureAwait(false)).ConfigureAwait(false);
        }
        finally
        {
            if (ownWindow is null)
                _turn.Release();
        }

        async Task<T> ShowAsync()
            => windows.GetBusyReason(window) is { } reason ? refuse(RefusalKind.Busy, reason) : await showAsync(window, token);
    }

    /// <summary>
    /// Notes the window of an extension that waits for the user, so the extension can ask over it.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <param name="window">The window, or <see langword="null"/> when it has closed.</param>
    /// <returns>The window before.</returns>
    public object? SetOwnWindow(ExtensionManifest extension, object? window)
    {
        object? before = _ownWindows.GetValueOrDefault(extension.Id);

        if (window is null)
            _ = _ownWindows.TryRemove(extension.Id, out _);
        else
            _ownWindows[extension.Id] = window;

        return before;
    }

    private async Task<QuestionOutcome> AskAsync(ExtensionManifest extension, Question question, CancellationToken cancellationToken)
        => await ShowInTurnAsync(
            extension,
            async (window, token) =>
            {
                string? answer = await windows!.ShowAsync(extension.Name, question, window, token);

                return answer is null
                    ? new QuestionOutcome(OutcomeKind.Refused) { Refusal = RefusalKind.Declined }
                    : new QuestionOutcome(OutcomeKind.Done) { Answer = question is MessageQuestion ? null : answer };
            },
            static (kind, reason) => new QuestionOutcome(OutcomeKind.Refused) { Reason = reason, Refusal = kind },
            cancellationToken).ConfigureAwait(false);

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

    private sealed class Asker(ExtensionQuestions all, ExtensionManifest extension) : IExtensionQuestions
    {
        public Task<QuestionOutcome> AskAsync(Question question, CancellationToken cancellationToken = default)
        {
            Check(question);

            return all.AskAsync(extension, question, cancellationToken);
        }
    }
}
