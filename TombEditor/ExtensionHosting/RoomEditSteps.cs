#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.Naming;
using TombEditor.Objects;
using TombEditor.Rooms;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Adds, moves, resizes, connects and deletes the rooms of an edit that was checked, with the undo steps that the same work by hand has.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="ids">Numbers the objects.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="cropping">Keeps the selected sectors on their place in a room that gets another size.</param>
/// <param name="flipRooms">Deletes flip rooms.</param>
/// <param name="deletion">Deletes rooms.</param>
internal sealed class RoomEditSteps(
    LevelSession session,
    LevelIds ids,
    ILevelDocument document,
    EditorUndoManager history,
    RoomCropping cropping,
    FlipRooms flipRooms,
    RoomDeletion deletion)
{
    /// <summary>Adds the new rooms, moves and resizes rooms and changes the portals. The rooms are not built yet.</summary>
    /// <param name="plan">What to do.</param>
    /// <param name="copied">Gets the objects that came with the copies of rooms.</param>
    /// <returns>The rooms to build.</returns>
    public IReadOnlySet<Room> Run(RoomEditPlan plan, List<CopiedObject> copied)
    {
        HashSet<Room> unbuilt = [];
        Dictionary<PortalInstance, PortalInstance> replaced = [];

        if (plan.ChangesStructure)
        {
            using var undo = new RoomStructureUndoInstance(history, FindTouched(plan));

            Add(plan.Additions, unbuilt, copied);
            RemovePortals(plan.LostPortals, unbuilt);
            Resize(plan.Resizes, unbuilt, replaced);
            Move(plan.Moves, unbuilt);
            Connect(plan.Portals, unbuilt);
            undo.Push();
        }

        Change(plan.PortalChanges, unbuilt, replaced);

        return unbuilt;
    }

    /// <summary>Deletes the rooms and the flip rooms, whose objects can be in other rooms by now.</summary>
    /// <param name="plan">What to do.</param>
    public void Delete(RoomEditPlan plan)
    {
        foreach (Room room in plan.FlipRoomDeletions)
            flipRooms.Delete(room);

        deletion.Delete(plan.Deletions, announceTriggers: false);
    }

    // The rooms of the level whose state the undo step holds. It adds their flip rooms, their neighbors and the rooms with triggers that point into them.
    private static IEnumerable<Room> FindTouched(RoomEditPlan plan)
        => plan.Moves.Keys
            .Concat(plan.Resizes.Select(static resize => resize.Room))
            .Concat(plan.LostPortals.Select(static portal => portal.Room))
            .Concat(plan.Portals.SelectMany(static portal => new[] { portal.Room, portal.Portal.AdjoiningRoom }))
            .Concat(plan.Additions.OfType<FlipRoomPlan>().Select(static flip => flip.Base))
            .Distinct()
            .Where(static room => room.ExistsInLevel);

    private void Add(List<RoomAdditionPlan> additions, HashSet<Room> unbuilt, List<CopiedObject> copied)
    {
        foreach (RoomAdditionPlan addition in additions)
        {
            Room room = addition.Room;

            switch (addition)
            {
                case RoomCopyPlan { Source: { } source }:
                    Copy(source, room, static instance => instance is not PortalInstance);
                    room.Name = addition.Name ?? CopyName.Of(source.Name);
                    session.Level.AssignRoomToFree(room);
                    break;

                case FlipRoomPlan flip:
                    Copy(flip.Base, room, static instance => instance.CopyToAlternateRooms);
                    FlipRooms.Add(session.Level, flip.Base, room, flip.FlipMap);
                    document.AnnounceRoomPropertiesChange(flip.Base);
                    break;

                default:
                    int slot = session.Level.AssignRoomToFree(room);

                    room.Name = addition.Name ?? "Room " + slot;
                    break;
            }

            unbuilt.Add(room);
        }

        if (additions.Count > 0)
            document.AnnounceRoomListChange();

        void Copy(Room source, Room room, Predicate<ObjectInstance> isMeant)
            => copied.AddRange(RoomCopy.CopyObjects(source, room, session.Level, isMeant).Select(copy => new CopiedObject(ids.GetId(copy.Source), ids.GetId(copy.Copy))));
    }

    private void RemovePortals(HashSet<PortalInstance> portals, HashSet<Room> unbuilt)
    {
        List<(PortalInstance Portal, Room Room)> removed = [.. portals.Select(static portal => (portal, portal.Room))];

        // The portals of the other side and of the flip rooms go along.
        foreach ((PortalInstance portal, Room room) in removed)
        {
            if (portal.Room is not null)
                room.RemoveObject(session.Level, portal);
        }

        foreach ((PortalInstance portal, Room room) in removed)
            document.AnnounceObjectChange(portal, ObjectChangeType.Remove, room);

        Touch(removed.SelectMany(static portal => portal.Room.Versions).Distinct(), unbuilt);
    }

    private void Resize(List<RoomResizePlan> resizes, HashSet<Room> unbuilt, Dictionary<PortalInstance, PortalInstance> replaced)
    {
        foreach (RoomResizePlan resize in resizes)
        {
            IReadOnlySet<Room> changed = RoomCropping.Resize(session.Level, resize.Room, resize.Area, resize.IsFloor, (old, copy) =>
            {
                ids.PassOn(old, copy);

                if (old is PortalInstance portal)
                    replaced[portal] = (PortalInstance)copy;
            });

            cropping.KeepSelectedSectors(resize.Room, resize.Area);

            foreach (Room room in changed)
                document.AnnounceRoomPropertiesChange(room);

            Touch(changed, unbuilt);
        }
    }

    private void Move(Dictionary<Room, VectorInt3> moves, HashSet<Room> unbuilt)
    {
        foreach (IGrouping<VectorInt3, Room> group in moves.GroupBy(static move => move.Value, static move => move.Key))
        {
            HashSet<Room> rooms = [.. group.SelectMany(static room => room.Versions)];

            Touch(RoomPositions.Move(rooms, group.Key), unbuilt);

            foreach (Room room in rooms)
                document.AnnounceRoomPositionChange(room);
        }
    }

    private void Connect(List<PortalAdditionPlan> portals, HashSet<Room> unbuilt)
    {
        foreach (PortalAdditionPlan plan in portals)
        {
            // Again, because a new flip room stands for its room only now.
            plan.Opposite.AdjoiningRoom = plan.Room;

            IReadOnlyList<ObjectInstance> added = plan.Room.AddPortals(session.Level, plan.Portal, plan.Opposite);

            foreach (ObjectInstance portal in added)
                document.AnnounceObjectChange(portal, ObjectChangeType.Add);

            Touch(added.Select(static portal => portal.Room), unbuilt);
        }
    }

    private void Change(List<PortalChangePlan> changes, HashSet<Room> unbuilt, Dictionary<PortalInstance, PortalInstance> replaced)
    {
        List<PortalChangePlan> current = [.. changes.Select(change => change with { Portal = GetCurrent(change.Portal) })];

        if (current.Count == 0)
            return;

        history.Push(current.Select(change => (UndoRedoInstance)new PortalPropertyUndoInstance(history, change.Portal)).ToList());

        foreach (PortalChangePlan change in current)
        {
            PortalInstance portal = change.Portal;
            PortalOpacity before = portal.Opacity;

            PortalValues.Write(change.Values, portal);

            // An opening that is filled has faces.
            if (portal.Opacity != before)
                unbuilt.Add(portal.Room);

            document.AnnounceObjectChange(portal, ObjectChangeType.Change);
        }

        // Two rooms that get another size can cut a portal one after the other.
        PortalInstance GetCurrent(PortalInstance portal)
        {
            while (replaced.TryGetValue(portal, out PortalInstance? next))
                portal = next;

            return portal;
        }
    }

    private void Touch(IEnumerable<Room> rooms, HashSet<Room> unbuilt)
    {
        foreach (Room room in rooms)
        {
            unbuilt.Add(room);
            document.AnnounceRoomSectorPropertiesChange(room);
        }
    }
}
