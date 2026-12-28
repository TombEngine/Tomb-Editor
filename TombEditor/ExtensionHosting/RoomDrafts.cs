#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombEditor.Rooms;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Copies of the rooms that an edit resizes or connects, with their portals and without other objects. The edit is tried on them, so that its check sees the sizes, the places and the portals that the rooms will have.
/// </summary>
internal sealed class RoomDrafts
{
    private readonly Level _level;
    private readonly Dictionary<Room, Room> _rooms = [];
    private readonly Dictionary<Room, FlipRoomPlan> _newFlipRooms;

    /// <summary>Initializes a new instance of the <see cref="RoomDrafts"/> class.</summary>
    /// <param name="level">The level, which does not change.</param>
    /// <param name="plan">What the edit does, with all but the new portals.</param>
    /// <param name="connected">The rooms that get a portal.</param>
    public RoomDrafts(Level level, RoomEditPlan plan, IEnumerable<Room> connected)
    {
        _level = level;
        _newFlipRooms = plan.Additions.OfType<FlipRoomPlan>().ToDictionary(static flip => flip.Base);

        Dictionary<Room, Room> bases = plan.Additions.OfType<FlipRoomPlan>().ToDictionary(static flip => flip.Room, static flip => flip.Base);

        foreach (Room room in connected.Select(room => room.AlternateBaseRoom ?? bases.GetValueOrDefault(room, room)).Concat(plan.Resizes.Select(static resize => resize.Room)))
        {
            Copy(room);

            foreach (PortalInstance portal in room.Versions.SelectMany(static version => version.Portals))
                Copy(portal.AdjoiningRoom);
        }

        CopyPortals(plan.LostPortals);

        foreach (RoomResizePlan resize in plan.Resizes)
            RoomCropping.Resize(level, _rooms[resize.Room], resize.Area, resize.IsFloor);

        foreach ((Room room, VectorInt3 delta) in plan.Moves)
        {
            if (!_rooms.TryGetValue(room, out Room? draft))
                continue;

            foreach (Room version in draft.Versions)
                version.Position += delta;
        }
    }

    /// <summary>Gets the copy of a room, or the room itself when the edit neither resizes nor connects it.</summary>
    /// <param name="room">The room.</param>
    /// <returns>The room to look at.</returns>
    public Room Get(Room room)
        => _rooms.GetValueOrDefault(room, room);

    /// <summary>Gives sectors the shapes that the edit gives them.</summary>
    /// <param name="sectors">The changes of sectors.</param>
    public void Shape(IEnumerable<SectorChangePlan> sectors)
    {
        foreach (SectorChangePlan sector in sectors)
        {
            if (sector.Shape is { } shape && _rooms.TryGetValue(sector.Room, out Room? draft))
                draft.GetSector(sector.Position).CopyShapeFrom(shape);
        }
    }

    /// <summary>Connects two copies.</summary>
    /// <param name="plan">The portal to add, whose sectors are inside both rooms.</param>
    /// <returns><see langword="false"/> when a sector has such a portal already.</returns>
    public bool TryConnect(PortalAdditionPlan plan)
    {
        Room room = _rooms[plan.Room];
        Room target = _rooms[plan.Portal.AdjoiningRoom];
        var portal = new PortalInstance(plan.Portal.Area, plan.Portal.Direction, target);
        var opposite = new PortalInstance(PortalInstance.GetOppositePortalArea(portal.Direction, portal.Area) + (room.SectorPos - target.SectorPos), PortalInstance.GetOppositeDirection(portal.Direction), room);

        if (!room.Versions.All(portal.IsValid) || !target.Versions.All(opposite.IsValid))
            return false;

        room.AddPortals(_level, portal, opposite);
        return true;
    }

    private void Copy(Room room)
    {
        if (_rooms.ContainsKey(room))
            return;

        Room draft = _rooms[room] = RoomCopy.Create(room, _level, null);

        if ((room.AlternateRoom ?? _newFlipRooms.GetValueOrDefault(room)?.Room) is not { } flipRoom)
            return;

        Room flipDraft = _rooms[flipRoom] = RoomCopy.Create(flipRoom, _level, null);

        draft.AlternateRoom = flipDraft;
        flipDraft.AlternateBaseRoom = draft;
    }

    private void CopyPortals(IReadOnlySet<PortalInstance> lost)
    {
        foreach ((Room room, Room draft) in _rooms)
        {
            // A new flip room gets the portals of its room.
            IEnumerable<PortalInstance> portals = room.AlternateBaseRoom is null && draft.AlternateBaseRoom is { } baseDraft ? baseDraft.Portals : room.Portals;

            foreach (PortalInstance portal in portals.Except(lost))
            {
                var copy = (PortalInstance)portal.Clone();

                copy.AdjoiningRoom = _rooms.GetValueOrDefault(portal.AdjoiningRoom, portal.AdjoiningRoom);
                draft.AddObjectAndSingularPortal(_level, copy);
            }
        }
    }
}
