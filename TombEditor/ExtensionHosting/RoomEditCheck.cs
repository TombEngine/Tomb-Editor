#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Extensions;
using TombEditor.Rooms;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Portals;
using TombLib.LevelData.RoomEditing;
using TombLib.Wad.Catalog;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Checks the changes of an edit that add, move, resize, delete and connect rooms.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="refusals">Says why a change is refused.</param>
internal sealed class RoomEditCheck(LevelSession session, LevelEditRefusals refusals)
{
    // Far beyond every level, and small enough for the places of all vertices to be exact.
    private const int MaxCoordinate = 1 << 20;

    /// <summary>Makes the new rooms and finds the ones to delete, so that the other changes can name the ones and not the others.</summary>
    /// <param name="edit">The edit.</param>
    /// <param name="targets">What the changes can name. It gets the new rooms and portals.</param>
    /// <param name="edited">Gets the new and the deleted rooms.</param>
    public void Prepare(LevelEdit edit, EditTargets targets, LevelEditPlan edited)
    {
        RoomEditPlan plan = edited.Structure;

        edit.ForEach<AddRoom>((added, index) => Add(new RoomAdditionPlan(CreateRoom(added), CheckName(added.Name)) { Number = CheckNumber(added.Number, plan) }, added.Id, index));
        edit.ForEach<CopyRoom>((copied, index) => Add(CreateCopy(copied, targets) with { Number = CheckNumber(copied.Number, plan) }, copied.Id, index));

        // A flip room can be that of a new room.
        edit.ForEach<AddFlipRoom>((added, index) => Add(CreateFlipRoom(added, targets, plan), added.Id, index));

        edit.ForEach<DeleteFlipRoom>(deleted =>
        {
            Room room = GetBase(targets.FindRoom(deleted.Room), plan);

            if (room.AlternateRoom is not { } flipRoom)
                throw refusals.Create("NoFlipRoom");

            Take(room, targets);
            targets.Delete(flipRoom);
            plan.FlipRoomDeletions.Add(room);
        });

        edit.ForEach<DeleteRoom>(deleted =>
        {
            Room room = targets.FindAnyRoom(deleted.Room);

            if (!room.ExistsInLevel || plan.Additions.OfType<FlipRoomPlan>().Any(flip => room.Versions.Contains(flip.Base)))
                throw refusals.Create("NewRoomDeleted");

            room = GetBase(room, plan);
            Take(room, targets);
            plan.Deletions.Add(room);

            foreach (Room version in room.Versions)
                targets.Delete(version);
        });

        CheckCount(edit, targets, plan);

        void Add(RoomAdditionPlan addition, RoomId? id, int index)
        {
            targets.Add(addition.Room, id);
            plan.Additions.Add(addition);
            edited.AddedRooms.Add(index, addition.Room);
        }
    }

    /// <summary>Checks where the rooms go and which portals they lose by that.</summary>
    /// <param name="edit">The edit.</param>
    /// <param name="targets">What the changes can name.</param>
    /// <param name="plan">The plan, which has the new and the deleted rooms already.</param>
    /// <returns>The rooms that get a portal or another size, as they are after the edit but for the new portals, or <see langword="null"/> when there are none.</returns>
    public RoomDrafts? CheckPlaces(LevelEdit edit, EditTargets targets, RoomEditPlan plan)
    {
        edit.ForEach<DeletePortal>(deleted =>
        {
            PortalInstance portal = targets.TakePortal(deleted.Portal);

            if (portal.Room is null)
                throw refusals.Create("ObjectGone");

            plan.NamedPortals.Add(portal);
            plan.LostPortals.UnionWith(GetConnection(portal));
        });

        HashSet<Room> unlocked = [];

        edit.ForEach<ChangeRoom>(changed =>
        {
            if (changed.IsLocked == false)
                unlocked.Add(targets.FindRoom(changed.Room));
        });

        edit.ForEach<MoveRoom>(moved =>
        {
            Room room = GetBase(targets.FindRoom(moved.Room), plan);

            Take(room, targets);

            VectorInt3 delta = CheckPosition(moved.Position) - room.Position;

            if (delta == VectorInt3.Zero)
                return;

            if (room.Versions.Any(version => version.Properties.Locked && !unlocked.Contains(version)))
                throw refusals.Create("RoomLocked", room.Name);

            plan.Moves.Add(room, delta);
        });

        edit.ForEach<ResizeRoom>(resized =>
        {
            Room room = GetBase(targets.FindRoom(resized.Room), plan);

            Take(room, targets);

            if (CheckResize(resized, room) is { } resize && resize.Area != room.LocalArea)
                plan.Resizes.Add(resize);
        });

        FindLostPortals(edit, targets, plan);

        Room[] connected = [.. edit.Changes.OfType<AddPortal>().SelectMany(static added => new[] { added.Room, added.Target }).Distinct().Select(targets.TryFindRoom).OfType<Room>()];

        return connected.Length > 0 || plan.Resizes.Count > 0 ? new RoomDrafts(session.Level, plan, connected) : null;
    }

    /// <summary>Checks the new portals and the values of the portals.</summary>
    /// <param name="edit">The edit.</param>
    /// <param name="targets">What the changes can name. It gets the new portals.</param>
    /// <param name="edited">Gets the portals.</param>
    /// <param name="drafts">The rooms that get a portal, with the shapes of their sectors after the edit.</param>
    public void CheckPortals(LevelEdit edit, EditTargets targets, LevelEditPlan edited, RoomDrafts? drafts)
    {
        RoomEditPlan plan = edited.Structure;

        edit.ForEach<AddPortal>((added, index) =>
        {
            Room room = targets.FindRoom(added.Room);
            Room target = targets.FindRoom(added.Target);

            if (GetBase(target, plan) != target)
                throw refusals.Create("PortalToFlipRoom");

            if (GetBase(room, plan) == target)
                throw refusals.Create("PortalToItself");

            PortalAdditionPlan addition = CheckPortal(added, room, target, drafts ?? throw new InvalidOperationException("The rooms of a new portal have no drafts."));

            targets.Add(addition.Portal, added.Id);
            targets.Add(addition.Opposite, added.OppositeId);
            targets.Take(addition.Portal);
            CheckValues(added, addition.Portal);
            plan.Portals.Add(addition);
            edited.Added.Add(index, addition.Portal);

            if (PortalValues.Differ(added, addition.Portal))
                plan.PortalChanges.Add(new PortalChangePlan(addition.Portal, added));
        });

        edit.ForEach<ChangePortal>(changed =>
        {
            PortalInstance portal = targets.TakePortal(changed.Portal);

            if (plan.LostPortals.Contains(portal) || (portal.Room is { } room && targets.Deleted.Contains(room)))
                throw refusals.Create("PortalGoes");

            CheckValues(changed, portal);

            if (PortalValues.Differ(changed, portal))
                plan.PortalChanges.Add(new PortalChangePlan(portal, changed));
        });
    }

    /// <summary>Refuses an edit whose deleted rooms take triggers of other rooms along that no change names.</summary>
    /// <param name="edit">The edit.</param>
    /// <param name="targets">What the changes can name.</param>
    /// <param name="edited">The plan, which has the changes of all triggers already.</param>
    /// <param name="lost">What the level loses.</param>
    public void CheckLostTriggers(LevelEdit edit, EditTargets targets, LevelEditPlan edited, LostTargets lost)
    {
        if (targets.Deleted.Count == 0)
            return;

        List<RoomAdditionPlan> additions = edited.Structure.Additions;
        HashSet<Room> copied = [.. additions.OfType<RoomCopyPlan>().Select(static copy => copy.Source), .. additions.OfType<FlipRoomPlan>().Select(static flip => flip.Base)];
        HashSet<Room> wanted = [];

        // The deleted triggers and those that get another target lose nothing.
        HashSet<TriggerInstance> settled = [.. edited.Triggers.Deletions, .. edited.Triggers.Changes.Select(static change => change.Trigger)];

        // The copy of a trigger points at what its source points at before the edit, so it goes too when that is in the deleted room.
        foreach (Room room in session.Level.ExistingRooms.Where(room => !targets.Deleted.Contains(room) || copied.Contains(room)))
        {
            foreach (TriggerInstance trigger in room.Triggers.Where(trigger => copied.Contains(room) || !settled.Contains(trigger)))
            {
                ITriggerParameter[] parameters = [.. TriggerState.Of(trigger).PointsAt];

                // A trigger goes with an object that the edit names.
                if (!parameters.Any(lost.IsDeleted))
                    wanted.UnionWith(parameters.Select(lost.FindDeletedRoom).OfType<Room>());
            }
        }

        edit.ForEach<DeleteFlipRoom>(change => Check(change.WithTriggers, [targets.FindAnyRoom(change.Room).Versions.First(static version => version.IsAlternate)]));
        edit.ForEach<DeleteRoom>(change => Check(change.WithTriggers, targets.FindAnyRoom(change.Room).Versions));

        void Check(bool isNamed, IEnumerable<Room> rooms)
        {
            if (!isNamed && rooms.Any(wanted.Contains))
                throw refusals.Create("TriggersPoint");
        }
    }

    /// <summary>Checks the number of a flipmap.</summary>
    /// <param name="number">The number.</param>
    /// <returns>The number as a room has it.</returns>
    public short CheckFlipMap(int number)
    {
        int highest = session.Level.Settings.Engine.Rooms.MaxFlipGroup(session.Level.Settings);

        return number >= 0 && number <= highest ? (short)number : throw refusals.Create("FlipMapRange", highest);
    }

    // The room itself, or the room of a flip room, also of one that the edit adds.
    private static Room GetBase(Room room, RoomEditPlan plan)
        => room.AlternateBaseRoom ?? plan.Additions.OfType<FlipRoomPlan>().FirstOrDefault(flip => flip.Room == room)?.Base ?? room;

    // A portal, those of the flip rooms, and the ones on the other side.
    private static IEnumerable<PortalInstance> GetConnection(PortalInstance portal)
    {
        PortalInstance? opposite = portal.FindOppositePortal(portal.Room);

        return new[] { portal, portal.FindAlternatePortal(portal.Room.AlternateOpposite), opposite, opposite?.FindAlternatePortal(opposite.Room.AlternateOpposite) }.OfType<PortalInstance>();
    }

    // A wall portal goes with its wall, and every other one loses the sectors that are outside or on the wall.
    private static bool IsOnMovedWall(PortalInstance portal, RoomResizePlan resize) => portal.Direction switch
    {
        PortalDirection.WallNegativeX => resize.Area.X0 != 0,
        PortalDirection.WallPositiveX => resize.Area.X1 != resize.Room.NumXSectors - 1,
        PortalDirection.WallNegativeZ => resize.Area.Y0 != 0,
        PortalDirection.WallPositiveZ => resize.Area.Y1 != resize.Room.NumZSectors - 1,
        _ => false
    };

    private void Take(Room room, EditTargets targets)
    {
        // The properties of the room are another matter.
        if (!targets.Take((room, "place")))
            throw refusals.Create("RoomTwice");
    }

    private Room CreateRoom(AddRoom added)
    {
        VectorInt3 position = CheckPosition(added.Position);

        CheckSize(added.Width, added.Length, VectorInt2.Zero, added.AllowOversized);

        if (added.Height is <= 0 or > MaxCoordinate)
            throw refusals.Create("RoomHeight", MaxCoordinate);

        return new Room(session.Level, added.Width, added.Length, session.Level.Settings.DefaultAmbientLight, ceiling: added.Height) { Position = position };
    }

    private RoomCopyPlan CreateCopy(CopyRoom copied, EditTargets targets)
    {
        Room source = targets.FindAnyRoom(copied.Room);

        if (!source.ExistsInLevel)
            throw refusals.Create("CopyOfNew");

        Room room = RoomCopy.Create(source, session.Level, null);

        if (copied.Position is { } position)
            room.Position = CheckPosition(position);

        return new RoomCopyPlan(room, CheckName(copied.Name), source);
    }

    private FlipRoomPlan CreateFlipRoom(AddFlipRoom added, EditTargets targets, RoomEditPlan plan)
    {
        Room room = targets.FindRoom(added.Room);

        if (room.Alternated || plan.Additions.OfType<FlipRoomPlan>().Any(flip => flip.Room == room || flip.Base == room))
            throw refusals.Create("HasFlipRoom");

        short flipMap = CheckFlipMap(added.FlipMap);
        Room flipRoom = RoomCopy.Create(room, session.Level, null);

        // As soon as it is in the level; the changes of the edit look at it before.
        flipRoom.Properties.Locked = false;

        return new FlipRoomPlan(flipRoom, room, flipMap);
    }

    private string? CheckName(string? name)
        => name is null || !string.IsNullOrWhiteSpace(name) ? name : throw refusals.Create("RoomNameEmpty");

    private int? CheckNumber(int? number, RoomEditPlan plan)
    {
        if (number is < 0 or >= Level.MaxNumberOfRooms)
            throw refusals.Create("RoomNumber", Level.MaxNumberOfRooms - 1);

        if (number is { } slot && (session.Level.Rooms[slot] is not null || plan.Additions.Exists(addition => addition.Number == slot)))
            throw refusals.Create("RoomNumberUsed", slot);

        return number;
    }

    private VectorInt3 CheckPosition(Vector3 position)
    {
        const int sector = (int)Level.SectorSizeUnit;

        if (!IsWhole(position.X, sector) || !IsWhole(position.Y, 1) || !IsWhole(position.Z, sector))
            throw refusals.Create("RoomPosition", sector, MaxCoordinate);

        return new VectorInt3((int)position.X / sector, (int)position.Y, (int)position.Z / sector);

        static bool IsWhole(float value, int step)
            => MathF.Abs(value) <= MaxCoordinate && value % step == 0;
    }

    // An old room can be larger than the engine takes; it need not shrink, but it does not grow either.
    private void CheckSize(int width, int length, VectorInt2 present, bool allowOversized)
    {
        const int highest = RoomResize.MaxOversizedDimensions;
        int largest = Math.Min(RoomResize.MaxDimensions(session.Level.Settings.Engine.LimitOf(Limit.RoomDimensions), allowOversized), highest);

        if (width < RoomResize.MinDimensions || length < RoomResize.MinDimensions || width > Math.Max(largest, present.X) || length > Math.Max(largest, present.Y))
            throw largest < highest ? refusals.Create("RoomSizeOfEngine", RoomResize.MinDimensions, largest, highest) : refusals.Create("RoomSize", RoomResize.MinDimensions, largest);
    }

    private RoomResizePlan CheckResize(ResizeRoom resized, Room room)
    {
        SectorArea area = resized.Area;

        CheckSize(area.Width, area.Length, room.SectorSize, resized.AllowOversized);

        if (resized.Fill is not (LevelSectorKind.Floor or LevelSectorKind.Wall))
            throw refusals.Create("FillKind");

        if (Math.Abs((long)area.X) > MaxCoordinate || Math.Abs((long)area.Z) > MaxCoordinate)
            throw refusals.Create("RoomPosition", (int)Level.SectorSizeUnit, MaxCoordinate);

        var sectors = new RectangleInt2(area.X, area.Z, area.X + area.Width - 1, area.Z + area.Length - 1);

        CheckPosition(new Vector3(room.Position.X + sectors.X0, 0, room.Position.Z + sectors.Y0) * Level.SectorSizeUnit);

        return new RoomResizePlan(room, sectors, resized.Fill == LevelSectorKind.Floor);
    }

    private void CheckCount(LevelEdit edit, EditTargets targets, RoomEditPlan plan)
    {
        Level level = session.Level;
        int existing = level.ExistingRooms.Count;
        int after = existing + plan.Additions.Count - targets.Deleted.Count;
        int highest = Math.Min(level.Settings.Engine.LimitOf(Limit.RoomMaxCount), Level.MaxNumberOfRooms);

        if (plan.Additions.Count > 0 && (after > highest || existing + plan.Additions.Count > Level.MaxNumberOfRooms))
        {
            // The first room that has no place.
            int places = Math.Min(highest - (after - plan.Additions.Count), Level.MaxNumberOfRooms - existing);
            var refusal = refusals.Create("TooManyRooms", highest);

            refusal.Change = edit.Changes.Index().Where(static change => change.Item is AddRoom or CopyRoom or AddFlipRoom).ElementAt(Math.Max(places, 0)).Index;
            throw refusal;
        }

        if (plan.Deletions.Count > 0 && after == 0)
        {
            var refusal = refusals.Create("LastRoom");

            refusal.Change = edit.Changes.Index().Last(static change => change.Item is DeleteRoom).Index;
            throw refusal;
        }
    }

    private void FindLostPortals(LevelEdit edit, EditTargets targets, RoomEditPlan plan)
    {
        HashSet<PortalInstance> lost = [];
        HashSet<PortalInstance> named = [.. plan.LostPortals];

        // The change of one side is enough to name a portal, so all of them are looked at before one is refused.
        edit.ForEach<DeleteRoom>(change => Find(FindLeading(change), change.WithPortals));
        edit.ForEach<MoveRoom>(change => Find(FindTorn(change), change.WithPortals));
        edit.ForEach<ResizeRoom>(change => Find(FindCut(change), change.WithPortals));

        edit.ForEach<DeleteRoom>(change => Refuse(FindLeading(change).Where(portal => !targets.Deleted.Contains(portal.AdjoiningRoom)), "PortalsLead"));
        edit.ForEach<MoveRoom>(change => Refuse(FindTorn(change), "PortalsTorn"));
        edit.ForEach<ResizeRoom>(change => Refuse(FindCut(change), "PortalsCut"));
        edit.ForEach<ResizeRoom>(CheckTriggers);

        plan.LostPortals.UnionWith(lost);

        void Find(IEnumerable<PortalInstance> portals, bool isNamed)
        {
            foreach (PortalInstance portal in portals)
            {
                // The resize itself cuts a portal of which something is left.
                if (FindResize(portal.Room) is not { } resize || targets.Deleted.Contains(portal.Room) || IsGone(portal, resize))
                    lost.UnionWith(GetConnection(portal));

                if (isNamed)
                    named.UnionWith(GetConnection(portal));
            }
        }

        void Refuse(IEnumerable<PortalInstance> portals, string reason)
        {
            if (!portals.All(named.Contains))
                throw refusals.Create(reason);
        }

        Room GetRoom(RoomId id)
            => GetBase(targets.FindAnyRoom(id), plan);

        RoomResizePlan? FindResize(Room room)
            => plan.Resizes.Find(resize => resize.Room == room);

        IEnumerable<PortalInstance> FindLeading(DeleteRoom change)
            => GetRoom(change.Room).Portals;

        IEnumerable<PortalInstance> FindTorn(MoveRoom change)
        {
            Room room = GetRoom(change.Room);

            return room.Portals.Where(portal =>
            {
                VectorInt3 delta = plan.Moves.GetValueOrDefault(room) - plan.Moves.GetValueOrDefault(portal.AdjoiningRoom);

                return delta.X != 0 || delta.Z != 0;
            });
        }

        IEnumerable<PortalInstance> FindCut(ResizeRoom change)
            => FindResize(GetRoom(change.Room)) is { } resize ? resize.Room.Portals.Where(portal => IsCut(portal, resize)) : [];

        void CheckTriggers(ResizeRoom change)
        {
            if (change.WithTriggers || FindResize(GetRoom(change.Room)) is not { } resize)
                return;

            // A trigger that the edit deletes or gives other sectors is named by that.
            HashSet<ObjectInstance> settled =
            [
                .. edit.Changes.Select(static other => other switch
                {
                    DeleteTrigger deleted => deleted.Trigger,
                    ChangeTrigger { Area: not null } changed => changed.Trigger,
                    _ => (ObjectId?)null
                }).OfType<ObjectId>().Select(targets.TryFindObject).OfType<ObjectInstance>()
            ];

            // The triggers of a copy come with it later, and no change can name them.
            IEnumerable<TriggerInstance> triggers = resize.Room.Versions.SelectMany(static version => version.Triggers).Where(trigger => !settled.Contains(trigger))
                .Concat(plan.Additions.Where(addition => GetBase(addition.Room, plan) == resize.Room).SelectMany(addition => plan.GetSource(addition.Room)?.Triggers ?? []));

            if (triggers.Any(trigger => !trigger.GetValidArea(resize.Area).Contains(trigger.Area)))
                throw refusals.Create("TriggersCut");
        }
    }

    private static bool IsCut(PortalInstance portal, RoomResizePlan resize)
        => IsOnMovedWall(portal, resize) || !portal.GetValidArea(resize.Area).Contains(portal.Area);

    private static bool IsGone(PortalInstance portal, RoomResizePlan resize)
        => IsOnMovedWall(portal, resize) || !portal.GetValidArea(resize.Area).Intersects(portal.Area);

    private PortalAdditionPlan CheckPortal(AddPortal added, Room room, Room target, RoomDrafts drafts)
    {
        Room draft = drafts.Get(room);
        RectangleInt2 area = refusals.CheckArea(added.Area, draft);

        refusals.CheckKnown<PortalSide>(added.Side);

        if (draft.CornerSelected(area))
            throw refusals.Create("PortalCorner");

        PortalDirection direction = PortalValues.GetDirection(added.Side);

        if (!PortalCandidates.Find([drafts.Get(target)], draft, area).Exists(candidate => candidate.Item1 == direction))
            throw refusals.Create("PortalNoContact");

        var plan = new PortalAdditionPlan(room, new PortalInstance(area, direction, target), new PortalInstance(area, PortalInstance.GetOppositeDirection(direction), room));

        return drafts.TryConnect(plan) ? plan : throw refusals.Create("PortalTaken");
    }

    private void CheckValues(PortalChange change, PortalInstance portal)
    {
        refusals.CheckKnown(change.Opacity);
        refusals.CheckKnown(change.Effect);
        refusals.CheckKnown(change.Mirrored);

        LevelPortal now = PortalValues.Read(portal);

        if (!session.Level.Settings.Engine.Objects.HasPortalMirror && ((change.Effect ?? now.Effect) != now.Effect || (change.Mirrored ?? now.Mirrored) != now.Mirrored))
            throw refusals.Create("NoMirror");
    }
}
