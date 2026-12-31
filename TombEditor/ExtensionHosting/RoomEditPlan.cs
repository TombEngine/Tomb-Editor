#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// What an edit does to the rooms and the portals, once it passed the checks. A room stands for its flip room too, except where a list says otherwise.
/// </summary>
internal sealed class RoomEditPlan
{
    /// <summary>Gets the rooms to add, in the order of the changes.</summary>
    public List<RoomAdditionPlan> Additions { get; } = [];

    /// <summary>Gets how far rooms move: sectors along X and Z, units along Y.</summary>
    public Dictionary<Room, VectorInt3> Moves { get; } = [];

    /// <summary>Gets the rooms that get another size.</summary>
    public List<RoomResizePlan> Resizes { get; } = [];

    /// <summary>Gets the portals that go before the rooms move, those of flip rooms and of the rooms behind them among them.</summary>
    public HashSet<PortalInstance> LostPortals { get; } = [];

    /// <summary>Gets the portals that the edit deletes by name.</summary>
    public HashSet<PortalInstance> NamedPortals { get; } = [];

    /// <summary>Gets the portals to add.</summary>
    public List<PortalAdditionPlan> Portals { get; } = [];

    /// <summary>Gets the portals that get other values.</summary>
    public List<PortalChangePlan> PortalChanges { get; } = [];

    /// <summary>Gets the rooms that lose their flip room.</summary>
    public List<Room> FlipRoomDeletions { get; } = [];

    /// <summary>Gets the rooms to delete.</summary>
    public List<Room> Deletions { get; } = [];

    /// <summary>Gets the portals, triggers and ghost blocks that a copy took the place of when a room got another size, once the changes were made.</summary>
    public Dictionary<ObjectInstance, ObjectInstance> Replaced { get; } = [];

    /// <summary>Gets a value indicating whether the edit does something that the undo keeps the state of whole rooms for.</summary>
    public bool ChangesStructure => Additions.Count > 0 || Moves.Count > 0 || Resizes.Count > 0 || LostPortals.Count > 0 || Portals.Count > 0;

    /// <summary>Gets a value indicating whether objects can go that no change names.</summary>
    public bool LosesObjects => Resizes.Count > 0 || LostPortals.Count > 0 || FlipRoomDeletions.Count > 0 || Deletions.Count > 0;

    /// <summary>Tells whether a room is a flip room that the edit adds.</summary>
    /// <param name="room">The room.</param>
    /// <returns><see langword="true"/> for a new flip room.</returns>
    public bool IsNewFlipRoom(Room room)
        => Additions.Exists(addition => addition is FlipRoomPlan && addition.Room == room);

    /// <summary>Gets the room of the level that a new room gets its objects from.</summary>
    /// <param name="room">The new room.</param>
    /// <returns>The room, or <see langword="null"/> for an empty one.</returns>
    public Room? GetSource(Room room) => Additions.Find(addition => addition.Room == room) switch
    {
        RoomCopyPlan copy => copy.Source,
        FlipRoomPlan flip => flip.Base.ExistsInLevel ? flip.Base : GetSource(flip.Base),
        _ => null
    };

    /// <summary>Tells whether nothing of a trigger is left when its room gets another size.</summary>
    /// <param name="trigger">The trigger.</param>
    /// <returns><see langword="true"/> when all its sectors are outside then.</returns>
    public bool CutsAway(TriggerInstance trigger)
        => Resizes.Exists(resize => trigger.Room.Versions.Contains(resize.Room) && !trigger.GetValidArea(resize.Area).Intersects(trigger.Area));

    /// <summary>Gets what stands for an object once the changes of rooms were made.</summary>
    /// <typeparam name="T">The kind of the object.</typeparam>
    /// <param name="instance">The object.</param>
    /// <returns>The object, or the copy that took its place.</returns>
    public T GetCurrent<T>(T instance) where T : ObjectInstance
    {
        // Two rooms that get another size can cut a portal one after the other.
        while (Replaced.TryGetValue(instance, out ObjectInstance? next))
            instance = (T)next;

        return instance;
    }
}

/// <summary>A room to add.</summary>
/// <param name="Room">The room with its sectors and its place, but without objects. It is not in the level yet.</param>
/// <param name="Name">The name, or <see langword="null"/> for the usual one.</param>
internal record RoomAdditionPlan(Room Room, string? Name)
{
    /// <summary>Gets the slot that the room gets, or <see langword="null"/> for a free one.</summary>
    public int? Number { get; init; }
}

/// <summary>A copy of a room to add.</summary>
/// <param name="Room">The copy, without objects.</param>
/// <param name="Name">The name, or <see langword="null"/> for the usual one.</param>
/// <param name="Source">The room.</param>
internal sealed record RoomCopyPlan(Room Room, string? Name, Room Source) : RoomAdditionPlan(Room, Name);

/// <summary>A flip room to add.</summary>
/// <param name="Room">The flip room, without objects.</param>
/// <param name="Base">The room that gets it.</param>
/// <param name="FlipMap">The number of the flipmap.</param>
internal sealed record FlipRoomPlan(Room Room, Room Base, short FlipMap) : RoomAdditionPlan(Room, null);

/// <summary>A room that gets another size.</summary>
/// <param name="Room">The room.</param>
/// <param name="Area">The sectors that it gets, in the numbers that they have now.</param>
/// <param name="IsFloor">Whether the new sectors are a floor instead of walls.</param>
internal sealed record RoomResizePlan(Room Room, RectangleInt2 Area, bool IsFloor);

/// <summary>A portal to add.</summary>
/// <param name="Room">The room, which can be a flip room.</param>
/// <param name="Portal">The portal, with the sectors and the room behind it.</param>
/// <param name="Opposite">The portal of the room behind it.</param>
internal sealed record PortalAdditionPlan(Room Room, PortalInstance Portal, PortalInstance Opposite);

/// <summary>A portal that gets other values.</summary>
/// <param name="Portal">The portal, which can be one that the edit adds.</param>
/// <param name="Values">The values.</param>
internal sealed record PortalChangePlan(PortalInstance Portal, PortalChange Values);
