namespace TombEditor.Extensions;

/// <summary>
/// The values that a portal gets. What is <see langword="null"/> stays as it is; a new portal has no opacity and no effect. They are for one side alone: the portal in the room behind it and those of the flip rooms have their own.
/// </summary>
public abstract record PortalChange : LevelChange
{
    private protected PortalChange()
    { }

    /// <summary>Gets what fills the opening.</summary>
    public LevelPortalOpacity? Opacity { get; init; }

    /// <summary>Gets the effect. An engine without mirrors takes no mirror.</summary>
    public LevelPortalEffect? Effect { get; init; }

    /// <summary>Gets all that a mirror shows besides the room, in an engine with mirrors. A new portal shows everything.</summary>
    /// <example>
    /// Lets every mirror of the level show Lara:
    /// <code>
    /// LevelChange[] changes = [.. level.Objects.Where(item =&gt; item.Portal is { Effect: LevelPortalEffect.Mirror } portal &amp;&amp; !portal.Mirrored.HasFlag(MirrorContents.Lara))
    ///     .Select(item =&gt; new ChangePortal(item.Id) { Mirrored = item.Portal!.Mirrored | MirrorContents.Lara })];
    /// </code>
    /// </example>
    public MirrorContents? Mirrored { get; init; }
}

/// <summary>
/// Connects two rooms by a portal: the one that is named and the one of the room behind it, and also those of the flip rooms of both. The rooms have to meet there after the edit, with the places, sizes and heights that it gives them.
/// </summary>
/// <remarks>
/// In a wall, the outer walls of the two rooms lie on each other by two rows of sectors, so the portal of the one room is next to that of the other. A sector has at most one portal in its floor, one in its ceiling and one in its wall.
/// </remarks>
/// <param name="Room">The room, or its flip room.</param>
/// <param name="Side">The side of the room.</param>
/// <param name="Area">The sectors: inside the outer walls for a floor or a ceiling, and along the outer wall without its corners for a wall.</param>
/// <param name="Target">The room behind the portal, which is no flip room.</param>
public sealed record AddPortal(RoomId Room, PortalSide Side, SectorArea Area, RoomId Target) : PortalChange
{
    /// <summary>Gets the id for the portal, made with <see cref="ObjectId.CreateNew"/>. Without it, the editor gives one.</summary>
    public ObjectId? Id { get; init; }

    /// <summary>Gets the id for the portal in the target, made with <see cref="ObjectId.CreateNew"/>, by which a <see cref="ChangePortal"/> of the same edit can name it. Without it, the editor gives one.</summary>
    public ObjectId? OppositeId { get; init; }
}

/// <summary>
/// Changes a portal.
/// </summary>
/// <param name="Portal">The portal.</param>
public sealed record ChangePortal(ObjectId Portal) : PortalChange;

/// <summary>
/// Deletes a portal with the one of the room behind it and those of the flip rooms of both. An edit can name both sides.
/// </summary>
/// <param name="Portal">The portal.</param>
public sealed record DeletePortal(ObjectId Portal) : LevelChange;
