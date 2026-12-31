using System.Collections.Generic;
using TombLib.Extensions;

namespace WadTool.Extensions;

/// <summary>
/// Changes of a wad that belong together.
/// </summary>
/// <param name="Title">What the step does, such as <c>Sort the statics</c>. The undo list shows it after the name of the extension; the step of a command has the title of the command.</param>
/// <param name="Changes">
/// The changes. They take effect together, whatever their order, so two objects can swap their slots. Each object is named by the slot that it had before the edit, and what a <see cref="CopyObjects"/>
/// copies is the object as it was before. An edit can move an object, give it other values, change its animations and light it, each once; an object that it deletes it can name only once.
/// </param>
/// <example>
/// A command that moves the selected statics to the end of the list:
/// <code>
/// if (await wads.ReadAsync(WadPlace.Destination, run.CancellationToken) is not { } wad)
///     return;
///
/// uint free = wad.Objects.Where(item =&gt; item.Slot.Kind == WadObjectKind.Static).Max(item =&gt; item.Slot.Number) + 1;
///
/// WadEditOutcome outcome = await edits.ApplyAsync(new WadEdit("Move to the end",
///     [.. selection.Get(WadPlace.Destination).Where(slot =&gt; slot.Kind == WadObjectKind.Static).Select(slot =&gt; new MoveObject(slot, slot with { Number = free++ }))])
/// {
///     ExpectedRevision = wad.Revision
/// });
///
/// if (outcome.Reason is { } reason)
///     messages.Show(reason);
/// </code>
/// </example>
public sealed record WadEdit(string Title, IReadOnlyList<WadChange> Changes)
{
    /// <summary>
    /// Gets the revision of the content that the edit was made for (<see cref="OpenWad.Revision"/>). The edit is refused when the wad has changed since, or another one was opened. Without it, the edit is
    /// applied to the wad as it is then.
    /// </summary>
    public long? ExpectedRevision { get; init; }
}

/// <summary>
/// What became of an edit of a wad.
/// </summary>
/// <param name="Kind">How it ended.</param>
/// <param name="Revision">The revision of the wad afterwards, which the next edit can expect.</param>
public sealed record WadEditOutcome(OutcomeKind Kind, long Revision) : EditOutcome(Kind, Revision)
{
    /// <summary>Gets the slots of the copies, in the order of the changes and of <see cref="CopyObjects.Copies"/>.</summary>
    public IReadOnlyList<WadSlot> Copied { get; init; } = [];

    /// <summary>
    /// Gets what the user would be told after the same work by hand, in the language of the user: collision boxes of animations that do not fit new meshes, or links that do not make one tree of the bones.
    /// Nobody is told by WadTool, so an extension shows the texts when they matter for its work.
    /// </summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}
