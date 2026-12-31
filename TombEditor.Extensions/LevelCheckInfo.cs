namespace TombEditor.Extensions;

/// <summary>
/// What a check of "Check level" is called and what it looks for.
/// </summary>
/// <param name="Id">
/// The check, named as in <see cref="LevelProblem.Check"/>: a word for one of the program, or the id of the extension in lower case, a slash and the name of the check (<see cref="LevelCheck.Name"/>). It does not depend on the
/// language, so it can be kept in a file.
/// </param>
/// <param name="Title">The name as in <see cref="LevelProblem.CheckTitle"/>, in the language of the program. That of a check of an extension begins with the name of the extension.</param>
public sealed record LevelCheckInfo(string Id, string Title)
{
    /// <summary>
    /// Gets what the check looks for, in a few sentences: in the language of the program for one of its own, and as the extension wrote it for one of an extension (<see cref="LevelCheck.Description"/>). It is
    /// <see langword="null"/> when the extension wrote nothing.
    /// </summary>
    public string? Description { get; init; }

    /// <summary>Gets the id of the extension that has the check, or <see langword="null"/> for a check of the program.</summary>
    public string? Extension { get; init; }
}
