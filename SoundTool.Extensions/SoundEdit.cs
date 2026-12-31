using System.Collections.Generic;
using TombLib.Extensions;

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
/// SoundCatalog content = await catalog.ReadAsync();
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
/// What became of an edit of the catalog.
/// </summary>
/// <param name="Kind">How it ended.</param>
/// <param name="Revision">The revision of the catalog afterwards, which the next edit can expect.</param>
public sealed record SoundEditOutcome(OutcomeKind Kind, long Revision) : EditOutcome(Kind, Revision);
