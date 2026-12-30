using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombEditor.Extensions;
using TombEditor.LevelProblems;
using TombLib.Extensions.Hosting;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// The level checks that the extensions have added. There is one list for the program, and each level that is opened runs them.
/// </summary>
public sealed class AddedLevelChecks
{
    private const int MaxNameLength = 64;
    private const int MaxTitleLength = 80;

    // No check of the program has it in its id.
    private const char IdSeparator = '/';

    private readonly List<AddedLevelCheck> _checks = [];

    /// <summary>
    /// Adds a check.
    /// </summary>
    /// <param name="extension">The extension that has it.</param>
    /// <param name="check">The check.</param>
    /// <exception cref="ArgumentException">The name is no name of a check, the title is empty, or the extension has a check with this name.</exception>
    public void Add(ExtensionManifest extension, LevelCheck check)
    {
        ArgumentNullException.ThrowIfNull(check);
        ArgumentNullException.ThrowIfNull(check.FindAsync, nameof(check));
        ArgumentException.ThrowIfNullOrWhiteSpace(check.Title, nameof(check));

        if (!IsName(check.Name))
            throw new ArgumentException($"The name of a check has up to {MaxNameLength} lower case letters, digits, dots and hyphens, and this one is \"{check.Name}\".", nameof(check));

        // The level keeps the id in what the user ignores, and the case of the id of an extension does not count.
        string id = extension.Id.ToLowerInvariant() + IdSeparator + check.Name;
        var entry = new LevelCheckEntry(id, AddedCheckTexts.Name(extension.Name, SingleLineText.Fit(check.Title, MaxTitleLength)), check.Description is { } description ? (FindingText)description : null) { Extension = extension.Id };

        lock (_checks)
        {
            if (_checks.Any(other => other.Entry.Id == id))
                throw new ArgumentException($"The extension has a check with the name \"{check.Name}\" already.", nameof(check));

            _checks.Add(new AddedLevelCheck(entry, check));
        }
    }

    /// <summary>
    /// Gets the checks of the extensions that run, by the ids of the extensions and then in the order of each. One that failed while it started takes no part.
    /// </summary>
    /// <returns>The checks.</returns>
    public IReadOnlyList<AddedLevelCheck> GetAll()
    {
        lock (_checks)
            return [.. _checks.Where(static check => ExtensionNotices.Counts(check.Check.FindAsync)).OrderBy(static check => check.Entry.Extension, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// Tells whether a check is one of an extension.
    /// </summary>
    /// <param name="checkId">The id of the check, such as <see cref="LevelCheckEntry.Id"/>.</param>
    /// <returns><see langword="true"/> for one of an extension.</returns>
    public static bool IsAdded(string checkId)
        => checkId.Contains(IdSeparator);

    /// <summary>
    /// Tells whether a text can be the name of a check or the code of a problem.
    /// </summary>
    /// <param name="name">The text.</param>
    /// <returns><see langword="true"/> when it can.</returns>
    public static bool IsName(string? name)
        => name is { Length: > 0 and <= MaxNameLength } && name.All(static letter => char.IsAsciiLetterLower(letter) || char.IsAsciiDigit(letter) || letter is '.' or '-');
}

/// <summary>
/// A check of an extension.
/// </summary>
/// <param name="entry">The check in the list of the checks.</param>
/// <param name="check">The check as the extension gave it.</param>
public sealed class AddedLevelCheck(LevelCheckEntry entry, LevelCheck check)
{
    /// <summary>Gets the check in the list of the checks.</summary>
    public LevelCheckEntry Entry => entry;

    /// <summary>Gets the check as the extension gave it.</summary>
    public LevelCheck Check => check;

    /// <summary>Gets or sets its last run, which can go on after nobody waits for it any more.</summary>
    public Task LastRun { get; set; } = Task.CompletedTask;
}
