using System;
using System.Collections.Generic;

namespace TombEditor.Extensions;

/// <summary>
/// Tells what happened to the open level since it was opened: the changes in the words of the undo list, what was undone and redone, and the saves between them.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
public interface ILevelHistory
{
    /// <summary>Gets everything that happened, oldest first. The editor keeps the newest 1000 entries, and another level starts with none.</summary>
    /// <example>
    /// A text with the changes since the last save:
    /// <code>
    /// string text = string.Join("\n", history.EntriesSinceSave.Select(entry =&gt; $"{entry.Time:t} {entry.Kind}: {entry.Title} ({string.Join(", ", entry.Rooms.Select(room =&gt; room.Name))})"));
    /// </code>
    /// </example>
    IReadOnlyList<LevelHistoryEntry> Entries { get; }

    /// <summary>Gets how many older entries are gone, because the editor keeps only the newest ones.</summary>
    int LostEntryCount { get; }

    /// <summary>Gets what happened after the last save, oldest first, or since the level was opened when it was not saved since then.</summary>
    IReadOnlyList<LevelHistoryEntry> EntriesSinceSave { get; }

    /// <summary>
    /// Gets whether the level has changes that were not saved. It can have some although <see cref="EntriesSinceSave"/> is empty, because a few changes have no undo step.
    /// </summary>
    bool HasUnsavedChanges { get; }
}

/// <summary>
/// One thing that happened to a level.
/// </summary>
/// <param name="Kind">What happened.</param>
/// <param name="Title">The text of the change as the undo list shows it, or the full path of the file for <see cref="LevelHistoryKind.Saved"/>.</param>
/// <param name="Time">When it happened.</param>
public sealed record LevelHistoryEntry(LevelHistoryKind Kind, string Title, DateTimeOffset Time)
{
    /// <summary>
    /// Gets the rooms whose sectors, objects or properties it changed, also rooms that came or went by it. A room that only lost or got the other side of a portal can be missing. The list is empty for a save, and for a change of what
    /// belongs to no room, such as a setting of the level.
    /// </summary>
    public IReadOnlyList<LevelHistoryRoom> Rooms { get; init; } = [];
}

/// <summary>
/// A room that something in the history of a level changed.
/// </summary>
/// <param name="Id">The id. The level need not have the room any more.</param>
/// <param name="Name">The name that the room had right after the change.</param>
public sealed record LevelHistoryRoom(RoomId Id, string Name);

/// <summary>
/// The kinds of things that happen to a level. A later version of the library can have more of them.
/// </summary>
public enum LevelHistoryKind
{
    /// <summary>The level was changed.</summary>
    Changed,

    /// <summary>A change was undone.</summary>
    Undone,

    /// <summary>An undone change was done again.</summary>
    Redone,

    /// <summary>The level was saved. An automatic backup is no save.</summary>
    Saved
}
