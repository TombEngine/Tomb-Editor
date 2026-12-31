using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// The undo steps as an extension sees them. The id of the extension that made a step is the author of the step, and the steps of the user have none.
/// </summary>
public static class OwnUndoSteps
{
    /// <summary>
    /// Reads the undo list, on the UI thread.
    /// </summary>
    /// <param name="history">The history.</param>
    /// <param name="extensionId">The id of the extension that asks.</param>
    /// <returns>The steps, newest first.</returns>
    public static IReadOnlyList<UndoStep> Read(UndoHistory history, string extensionId)
        => [.. history.UndoDescriptions.Zip(history.UndoAuthors, (title, author) => new UndoStep(title, author == extensionId))];

    /// <summary>
    /// Tells why an undo of an own step was refused.
    /// </summary>
    /// <param name="result">What the history did.</param>
    /// <param name="notOwn">Why a step of someone else stays, for the user.</param>
    /// <param name="describeFailure">Says that the undo failed with a message.</param>
    /// <returns>The reason, or <see langword="null"/> when the step was undone.</returns>
    /// <exception cref="OperationCanceledException">The undo was cancelled.</exception>
    public static (RefusalKind Kind, string Reason)? GetRefusal(UndoResult result, string notOwn, Func<string, string> describeFailure) => result.Outcome switch
    {
        UndoOutcome.Applied => null,
        UndoOutcome.NotByAuthor or UndoOutcome.NothingToApply => (RefusalKind.NotPossible, notOwn),
        UndoOutcome.Refused => (RefusalKind.NotPossible, result.Message ?? notOwn),
        UndoOutcome.Canceled => throw new OperationCanceledException(),
        _ => (RefusalKind.Failed, describeFailure(result.Exception?.Message ?? result.Message ?? string.Empty))
    };
}
