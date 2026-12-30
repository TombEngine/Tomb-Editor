using System.Collections.Generic;

namespace TombEditor.Extensions;

/// <summary>
/// What the last run of "Check level" found.
/// </summary>
/// <param name="Revision">The revision of the level that was checked (<see cref="IOpenLevel.Revision"/>).</param>
/// <param name="Items">The problems in the order of the list: errors, warnings, information.</param>
/// <remarks>
/// A check without problems found none, unless it is among <see cref="FailedChecks"/>.
/// </remarks>
public sealed record LevelCheckResult(long Revision, IReadOnlyList<LevelProblem> Items)
{
    /// <summary>
    /// Gets the checks that failed, named as in <see cref="LevelProblem.Check"/>: they threw, returned something wrong or did not end. In place of what each would have found, there is one warning that says why.
    /// </summary>
    public IReadOnlyList<string> FailedChecks { get; init; } = [];

    /// <summary>Gets whether the level was changed since it was checked. Ignoring a problem is no such change, although it counts for the revision.</summary>
    public bool IsOutdated { get; init; }
}

/// <summary>
/// A problem in the list.
/// </summary>
/// <param name="Check">The check that found it: a word for one of the program, or the id of the extension in lower case, a slash and the name of the check (<see cref="LevelCheck.Name"/>).</param>
/// <param name="CheckTitle">The name of the check as the list shows it.</param>
/// <param name="Finding">
/// What it found, in the language of the program. The code of a problem that the program itself found is empty when the user cannot ignore it, and has other letters than that of an extension.
/// </param>
public sealed record LevelProblem(string Check, string CheckTitle, LevelFinding Finding)
{
    /// <summary>Gets the id of the extension that has the check, or <see langword="null"/> for a check of the program.</summary>
    public string? Extension { get; init; }

    /// <summary>Gets whether the user ignores it.</summary>
    public bool IsIgnored { get; init; }

    /// <summary>Gets the note that the user wrote when ignoring it, or <see langword="null"/>.</summary>
    public string? Note { get; init; }
}

/// <summary>
/// Tells that all checks of the level ran to their end.
/// </summary>
/// <param name="Result">What they found.</param>
public sealed record LevelCheckNotice(LevelCheckResult Result);
