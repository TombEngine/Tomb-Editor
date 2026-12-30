#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombEditor.Rooms;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;
using TombLib.Utils;
using TombLib.Wad.Catalog;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Checks and does what turns, mirrors, merges or splits rooms (<see cref="TurnRooms"/>, <see cref="MergeRooms"/>, <see cref="SplitRoom"/>), with what does it for the menu.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="ids">Numbers the rooms and the objects.</param>
/// <param name="transforms">Turns and mirrors rooms.</param>
/// <param name="merging">Merges rooms.</param>
/// <param name="splitting">Splits rooms.</param>
/// <param name="refusals">Says why a change is refused.</param>
internal sealed class RoomWork(LevelSession session, LevelIds ids, RoomTransforms transforms, RoomMerging merging, RoomSplitting splitting, LevelEditRefusals refusals)
{
    /// <summary>Checks an edit for such work.</summary>
    /// <param name="edit">The edit.</param>
    /// <param name="targets">Finds the rooms.</param>
    /// <returns>What to do, or <see langword="null"/> when the edit has no such change.</returns>
    /// <exception cref="LevelEditRefusedException">It is not possible with these rooms, or the edit has other changes too.</exception>
    public RoomWorkPlan? Check(LevelEdit edit, EditTargets targets)
    {
        RoomWorkPlan? plan = null;

        edit.ForEach<LevelChange>(change =>
        {
            if (change is not (TurnRooms or MergeRooms or SplitRoom))
                return;

            if (edit.Changes.Count > 1)
                throw refusals.Create("RoomWorkAlone");

            plan = change switch
            {
                TurnRooms turn => Check(turn, FindRooms(turn.Rooms, targets)),
                MergeRooms merge => Check(merge, FindRooms(merge.Rooms, targets)),
                SplitRoom split => Check(split, FindRooms([split.Room], targets)[0]),
                _ => null
            };
        });

        return plan;
    }

    /// <summary>Does the work.</summary>
    /// <param name="work">What to do.</param>
    /// <returns>The rooms that came into the level.</returns>
    public IReadOnlyList<Room> Run(RoomWorkPlan work)
    {
        // One that was cut into several parts lives on in the first of them.
        HashSet<ObjectInstance> replaced = [];

        switch (work)
        {
            case TurnPlan turn:
                return transforms.Transform(turn.Rooms, turn.Transformation, static _ => true, keepsView: true) ?? [];

            case SplitPlan split:
                return [.. splitting.Split(split.Room, split.Area, keepsView: true, PassOn).Versions];

            default:
                merging.Merge(((MergePlan)work).Rooms, static _ => true, static (_, _) => true, keepsView: true, PassOn);

                return [];
        }

        void PassOn(ObjectInstance old, ObjectInstance copy)
        {
            if (replaced.Add(old))
                ids.PassOn(old, copy);
        }
    }

    // A flip room stands for its room.
    private static Room[] FindRooms(IReadOnlyList<RoomId> rooms, EditTargets targets)
    {
        ArgumentNullException.ThrowIfNull(rooms);

        return [.. rooms.Select(targets.FindRoom).Select(static room => room.AlternateBaseRoom ?? room).Distinct()];
    }

    private TurnPlan Check(TurnRooms change, Room[] rooms)
    {
        refusals.CheckKnown<RoomTurn>(change.Turn);

        if (rooms.Length == 0)
            throw refusals.Create("TurnNone");

        Room[] all = [.. rooms.SelectMany(static room => room.Versions)];

        if (!change.WithPortals && NeighborPortals.FindOutside(all.ToHashSet()).Count > 0)
            throw refusals.Create("PortalsOutside");

        // As the commands of the editor turn them.
        return new TurnPlan(all, change.Turn switch
        {
            RoomTurn.Clockwise => new RectTransformation { QuadrantRotation = -1 },
            RoomTurn.Counterclockwise => new RectTransformation { QuadrantRotation = 1 },
            RoomTurn.MirrorX => new RectTransformation { MirrorX = true },
            _ => new RectTransformation { MirrorX = true, QuadrantRotation = 2 }
        });
    }

    private MergePlan Check(MergeRooms change, Room[] rooms)
    {
        if (rooms.Length < 2)
            throw refusals.Create("MergeOne");

        var merge = new RoomMerge(rooms);

        if (merge.Overlaps && !change.AllowOverlap)
            throw refusals.Create("MergeOverlap", string.Join(", ", rooms.Select(static room => room.Name)));

        refusals.CheckRoomSize(merge.Size, VectorInt2.Zero, session.Level.Settings, change.AllowOversized);

        return new MergePlan(rooms);
    }

    private SplitPlan Check(SplitRoom change, Room room)
    {
        Level level = session.Level;
        RectangleInt2 area = refusals.CheckArea(change.Area, room);

        if (RoomSplitting.GetArea(room, area) is null)
            throw refusals.Create("SplitSmall");

        int highest = Math.Min(level.Settings.Engine.LimitOf(Limit.RoomMaxCount), Level.MaxNumberOfRooms);

        if (level.ExistingRooms.Count + room.Versions.Count() > highest)
            throw refusals.Create("TooManyRooms", highest);

        return new SplitPlan(room, area);
    }
}

/// <summary>What turns, merges or splits rooms.</summary>
internal abstract record RoomWorkPlan;

/// <summary>A turn or a mirror.</summary>
/// <param name="Rooms">The rooms with their flip rooms.</param>
/// <param name="Transformation">The turn or the mirror.</param>
internal sealed record TurnPlan(IReadOnlyList<Room> Rooms, RectTransformation Transformation) : RoomWorkPlan;

/// <summary>A merge.</summary>
/// <param name="Rooms">The rooms in the order of their priority.</param>
internal sealed record MergePlan(IReadOnlyCollection<Room> Rooms) : RoomWorkPlan;

/// <summary>A split.</summary>
/// <param name="Room">The room.</param>
/// <param name="Area">The sectors within the outer walls of the new room.</param>
internal sealed record SplitPlan(Room Room, RectangleInt2 Area) : RoomWorkPlan;
