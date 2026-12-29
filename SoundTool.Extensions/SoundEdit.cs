using System.Collections.Generic;

namespace SoundTool.Extensions;

/// <summary>
/// Changes of a catalog that belong together.
/// </summary>
/// <param name="Title">The text of the step in the undo list. The step of a command has the title of the command.</param>
/// <param name="Changes">
/// The changes. They take effect together, whatever their order, so two sounds can swap their ids. Each sound is named by the id that it had before the edit. An edit can set the values of a sound and
/// change its id; otherwise it can name each sound only once.
/// </param>
/// <example>
/// A command that makes the selected sounds quieter:
/// <code>
/// SoundCatalog content = catalog.Read();
/// IReadOnlyList&lt;int&gt; selected = selection.Get();
///
/// SoundEditOutcome outcome = await edits.ApplyAsync(new SoundEdit("Halve the volume",
///     [.. content.Sounds.Where(sound =&gt; selected.Contains(sound.Id)).Select(sound =&gt; new SetSound(sound with { Volume = sound.Volume / 2 }))])
/// {
///     ExpectedRevision = content.Revision
/// });
///
/// if (outcome.Reason is { } reason)
///     messages.Show(reason);
/// </code>
/// </example>
public sealed record SoundEdit(string Title, IReadOnlyList<SoundChange> Changes)
{
    /// <summary>
    /// Gets the revision of the content that the edit was made for (<see cref="SoundCatalog.Revision"/>). The edit is refused when the catalog has changed since, or another one was opened. Without it,
    /// the edit is applied to the catalog as it is then.
    /// </summary>
    public long? ExpectedRevision { get; init; }
}

/// <summary>
/// What became of an edit.
/// </summary>
/// <param name="Kind">How it ended.</param>
/// <param name="Revision">The revision of the catalog afterwards, which the next edit can expect.</param>
public sealed record SoundEditOutcome(SoundEditOutcomeKind Kind, long Revision)
{
    /// <summary>Gets why the edit was refused, in the language of the user, or <see langword="null"/>.</summary>
    public string? Reason { get; init; }

    /// <summary>Gets the index in <see cref="SoundEdit.Changes"/> of the change that is not possible, or <see langword="null"/> when the edit was refused for another reason.</summary>
    public int? RefusedChange { get; init; }
}

/// <summary>
/// How an edit ended. Later versions can add values.
/// </summary>
public enum SoundEditOutcomeKind
{
    /// <summary>The catalog has the changes, as one undo step.</summary>
    Applied,

    /// <summary>The catalog was already as the edit wants it.</summary>
    Unchanged,

    /// <summary>Nothing was changed. <see cref="SoundEditOutcome.Reason"/> tells why.</summary>
    Refused
}
