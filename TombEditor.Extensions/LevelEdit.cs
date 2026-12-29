using System.Collections.Generic;

namespace TombEditor.Extensions;

/// <summary>
/// Changes of a level that belong together.
/// </summary>
/// <param name="Title">The text of the step in the undo list. The step of a command has the title of the command, and that of a stroke the title of the tool.</param>
/// <param name="Changes">
/// The changes. They take effect together, whatever their order, so two objects can swap their names. An edit can name each object only once, and so each sector (<see cref="ChangeSector"/>), the added faces of each face (<see cref="ChangeAddedFaces"/>), each room to change its properties
/// (<see cref="ChangeRoom"/>), and each room to move, resize or delete it.
/// </param>
/// <remarks>
/// <para>
/// A change can name rooms and objects that the edit adds, by an id that the extension made for them (<see cref="RoomId.CreateNew"/>, <see cref="ObjectId.CreateNew"/>). So one edit can add a room and fill it. After the edit the id is that of
/// the room or the object, for as long as the level is open. When the edit is refused, the id is still free for another try.
/// </para>
/// <para>
/// Places in the level, sectors and heights are always the ones after the edit. An object of a room that moves goes along, and one that also gets a place of its own is at that place in the end. What a <see cref="CopyRoom"/> or an <see cref="AddFlipRoom"/>
/// copies is the room as it was before the edit.
/// </para>
/// </remarks>
public sealed record LevelEdit(string Title, IReadOnlyList<LevelChange> Changes)
{
    /// <summary>
    /// Gets the revision of the content that the edit was made for (<see cref="LevelContent.Revision"/>). The edit is refused when the level has changed since. Without it, the edit is applied to the level as it is
    /// then.
    /// </summary>
    public long? ExpectedRevision { get; init; }
}

/// <summary>
/// What became of an edit.
/// </summary>
/// <param name="Kind">How it ended.</param>
/// <param name="Revision">The revision of the level afterwards, which the next edit can expect.</param>
public sealed record LevelEditOutcome(LevelEditOutcomeKind Kind, long Revision)
{
    /// <summary>Gets the objects, portals and triggers that the edit added: one for each <see cref="AddObject"/>, <see cref="AddPortal"/> and <see cref="AddTrigger"/>, in the order of the changes.</summary>
    public IReadOnlyList<ObjectId> Added { get; init; } = [];

    /// <summary>Gets the rooms that the edit added, copies and flip rooms among them, in the order of its changes.</summary>
    public IReadOnlyList<RoomId> AddedRooms { get; init; } = [];

    /// <summary>Gets the objects of the copied rooms and of the new flip rooms, with what each is a copy of, but for those that the edit took away again.</summary>
    public IReadOnlyList<CopiedObject> Copied { get; init; } = [];

    /// <summary>
    /// Gets the objects, triggers and portals that went with what the edit deleted, moved or resized, without a <see cref="DeleteObject"/>, <see cref="DeletePortal"/> or <see cref="DeleteTrigger"/> of their own. A trigger or a portal that was cut has not gone.
    /// </summary>
    public IReadOnlyList<ObjectId> AlsoDeleted { get; init; } = [];

    /// <summary>Gets the faces that should get a texture or added faces (<see cref="ChangeAddedFaces"/>) and that their sectors do not show after the edit. These were left out, and all else was done.</summary>
    public IReadOnlyList<MissingFace> MissingFaces { get; init; } = [];

    /// <summary>Gets why the edit was refused, in the language of the user.</summary>
    public string? Reason { get; init; }

    /// <summary>Gets the index in <see cref="LevelEdit.Changes"/> of the change that is not possible, or <see langword="null"/> when the edit was refused for another reason.</summary>
    public int? RefusedChange { get; init; }
}

/// <summary>
/// An object that came into the level with a copy of a room.
/// </summary>
/// <param name="Source">The object that it is a copy of.</param>
/// <param name="Copy">The object.</param>
public sealed record CopiedObject(ObjectId Source, ObjectId Copy);

/// <summary>
/// A face that a sector does not show.
/// </summary>
/// <param name="Room">The room.</param>
/// <param name="X">The place of the sector along X.</param>
/// <param name="Z">The place of the sector along Z.</param>
/// <param name="Face">The face.</param>
public sealed record MissingFace(RoomId Room, int X, int Z, LevelFace Face);

/// <summary>
/// How an edit can end.
/// </summary>
public enum LevelEditOutcomeKind
{
    /// <summary>The level was changed.</summary>
    Applied,

    /// <summary>The level has all of it already. Nothing was changed, and there is no undo step.</summary>
    Unchanged,

    /// <summary>The edit was not possible. The level is as it was, and there is no undo step.</summary>
    Refused
}
