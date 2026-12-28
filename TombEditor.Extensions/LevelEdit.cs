using System.Collections.Generic;

namespace TombEditor.Extensions;

/// <summary>
/// Changes of a level that belong together.
/// </summary>
/// <param name="Title">The text of the step in the undo list. The step of a command has the title of the command, and that of a stroke the title of the tool.</param>
/// <param name="Changes">
/// The changes. They take effect together, so two objects can swap their names. An edit can name each object only once, and so
/// each room to give it a name or tags and each sector.
/// </param>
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
    /// <summary>Gets the objects that the edit added, in the order of its changes.</summary>
    public IReadOnlyList<ObjectId> Added { get; init; } = [];

    /// <summary>Gets the faces that should get a texture and that their sectors do not show after the edit. Their textures were left out, and all else was done.</summary>
    public IReadOnlyList<MissingFace> MissingFaces { get; init; } = [];

    /// <summary>Gets why the edit was refused, in the language of the user.</summary>
    public string? Reason { get; init; }

    /// <summary>Gets the index in <see cref="LevelEdit.Changes"/> of the change that is not possible, or <see langword="null"/> when the edit was refused for another reason.</summary>
    public int? RefusedChange { get; init; }
}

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
