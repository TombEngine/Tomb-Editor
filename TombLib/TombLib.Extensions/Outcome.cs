namespace TombLib.Extensions;

/// <summary>
/// What became of something that an extension asked a program to do.
/// </summary>
/// <param name="Kind">How it ended.</param>
public abstract record Outcome(OutcomeKind Kind)
{
    /// <summary>Gets why it was refused, in the language of the user, or <see langword="null"/> when it was not.</summary>
    public string? Reason { get; init; }

    /// <summary>Gets why it was refused, for the code of the extension, or <see langword="null"/> when it was not.</summary>
    public RefusalKind? Refusal { get; init; }
}

/// <summary>
/// What became of an edit of the open file.
/// </summary>
/// <param name="Kind">How it ended.</param>
/// <param name="Revision">The revision of the content afterwards, which the next edit can expect.</param>
public abstract record EditOutcome(OutcomeKind Kind, long Revision) : Outcome(Kind)
{
    /// <summary>Gets the index of the change in the list of the edit that is not possible, or <see langword="null"/> when the edit was refused for another reason.</summary>
    public int? RefusedChange { get; init; }
}

/// <summary>
/// How something that an extension asked for ended. Later versions can add values.
/// </summary>
public enum OutcomeKind
{
    /// <summary>It was done. An edit is an undo step.</summary>
    Done,

    /// <summary>Everything was as it should be already. An edit has left no undo step.</summary>
    Unchanged,

    /// <summary>Nothing was changed. <see cref="Outcome.Reason"/> tells the user why, and <see cref="Outcome.Refusal"/> the extension.</summary>
    Refused
}

/// <summary>
/// Why something was refused. Later versions can add values.
/// </summary>
public enum RefusalKind
{
    /// <summary>It is not possible, and another try would end in the same way.</summary>
    NotPossible,

    /// <summary>The program or the user is in the middle of something, such as a window that is open. A later try can succeed.</summary>
    Busy,

    /// <summary>The content has changed since the expected revision. Read it again and make a new edit.</summary>
    Changed,

    /// <summary>What it is about is not open.</summary>
    NothingOpen,

    /// <summary>The user was asked and did not want it.</summary>
    Declined,

    /// <summary>It failed with an error.</summary>
    Failed
}
