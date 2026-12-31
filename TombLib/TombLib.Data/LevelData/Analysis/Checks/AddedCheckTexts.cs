#nullable enable

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>What the list of the problems says about a check that is not one of the program (<see cref="LevelChecks.All"/>), such as one of an extension.</summary>
public static class AddedCheckTexts
{
    private static readonly FindingFormat s_name = new("Added.Name", "{0}: {1}");
    private static readonly FindingFormat s_didNotEnd = new("Added.DidNotEnd", "It did not end, and has not said how far it is for {0} seconds.");
    private static readonly FindingFormat s_stillRunning = new("Added.StillRunning", "It is still busy with an earlier check of the level.");
    private static readonly FindingFormat s_more = new("Added.More", "This check found {0} more problems, which are not in the list.");
    private static readonly FindingFormat s_runStopped = new("Added.RunStopped", "The check of the level was stopped.");
    private static readonly FindingFormat s_notNow = new("Added.NotNow", "The level cannot be checked by a check itself or by the work before a build.");

    /// <summary>Gets why a check has no findings that did not begin, because it goes on with a run before.</summary>
    public static FindingText StillRunning => s_stillRunning;

    /// <summary>Gets why a run has no result that the user stopped.</summary>
    public static FindingText RunStopped => s_runStopped;

    /// <summary>Gets why a run does not begin that a check or the work before a build asks for.</summary>
    public static FindingText NotNow => s_notNow;

    /// <summary>Names a check.</summary>
    /// <param name="owner">Who added it.</param>
    /// <param name="title">Its own name.</param>
    /// <returns>The name for the list of the checks.</returns>
    public static FindingText Name(string owner, string title)
        => s_name.With(owner, title);

    /// <summary>Says why a check has no findings that went on without a sign of life.</summary>
    /// <param name="seconds">How long it gave none.</param>
    /// <returns>The reason.</returns>
    public static FindingText DidNotEnd(int seconds)
        => s_didNotEnd.With(seconds);

    /// <summary>Makes the note that stands for the findings of a check that are too many.</summary>
    /// <param name="checkId">The id of the check.</param>
    /// <param name="count">How many are left out.</param>
    /// <returns>The note. Whoever ignores that of one check still hears of the others.</returns>
    public static LevelFinding More(string checkId, int count)
        => new(checkId, LevelFindingSeverity.Information, null, null, s_more.With(count), null) { Id = s_more.Key + "." + checkId };
}
