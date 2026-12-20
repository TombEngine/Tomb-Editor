#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers.Pathfinding.Preview;

/// <summary>
/// Tells whether an enemy at one place can reach another place by the pathfinding data, as the engines search it: the boxes of both places must be in
/// the same zone of the enemy's kind. A path of boxes between them shows how: the steps up and down, the jumps and the monkey swings it takes, which the
/// engine checks against the limits of each enemy.
/// </summary>
public static class EnemyReach
{
    /// <summary>The most boxes that a path holds; a longer path is cut.</summary>
    public const int MaxPathBoxes = 200;

    /// <summary>Finds the place of Lara: the sector of the first Lara of the level, in the order of the rooms.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The place, or <see langword="null"/> when no Lara is placed.</returns>
    public static EnemyPlace? LaraOf(Level level)
    {
        foreach (Room room in level.ExistingRooms)
        {
            foreach (MoveableInstance moveable in room.Objects.OfType<MoveableInstance>())
            {
                if (moveable.WadObjectId != WadMoveableId.Lara)
                    continue;

                VectorInt2 sector = moveable.SectorPosition;
                return new EnemyPlace(room, Math.Clamp(sector.X, 0, room.NumXSectors - 1), Math.Clamp(sector.Y, 0, room.NumZSectors - 1));
            }
        }

        return null;
    }

    /// <summary>Gets the box and zone of a place for a kind of enemy.</summary>
    /// <param name="preview">The pathfinding data.</param>
    /// <param name="zone">The kind of enemy, one of <see cref="PathfindingPreview.Zones"/>.</param>
    /// <param name="flipped">Whether the flip maps are on: a base room with a flip room is read as its flip room, a flip room as its base room while they are off.</param>
    /// <param name="place">The place.</param>
    /// <returns>The place with its box, zone and floor.</returns>
    public static EnemyReachEnd Locate(PathfindingPreview preview, EnemyZone zone, bool flipped, EnemyPlace place)
    {
        Room room = PathfindingPreview.RoomIn(place.Room, flipped);
        int box = preview.BoxAt(room, place.X, place.Z);

        if (box == PathfindingData.NoBox || !preview.Exists(box, flipped))
            return new EnemyReachEnd(room, place.X, place.Z, PathfindingData.NoBox, null, null);

        return new EnemyReachEnd(room, place.X, place.Z, box, preview.ZoneOf(zone, flipped, box), preview.FloorOf(preview.Data.Boxes[box]));
    }

    /// <summary>Tells whether an enemy at one place can reach another.</summary>
    /// <param name="preview">The pathfinding data.</param>
    /// <param name="zone">The kind of enemy, one of <see cref="PathfindingPreview.Zones"/>.</param>
    /// <param name="flipped">Whether the flip maps are on.</param>
    /// <param name="from">The place of the enemy.</param>
    /// <param name="to">The place it should reach.</param>
    /// <returns>The answer, with a path of boxes when the places are in one zone.</returns>
    public static EnemyReachResult Find(PathfindingPreview preview, EnemyZone zone, bool flipped, EnemyPlace from, EnemyPlace to)
    {
        EnemyReachEnd start = Locate(preview, zone, flipped, from);
        EnemyReachEnd goal = Locate(preview, zone, flipped, to);

        if (start.Zone is null)
            return EnemyReachResult.Without(EnemyReachOutcome.StartInNoBox, start, goal);

        if (goal.Zone is null)
            return EnemyReachResult.Without(EnemyReachOutcome.GoalInNoBox, start, goal);

        if (start.Zone != goal.Zone)
            return EnemyReachResult.Without(EnemyReachOutcome.OtherZone, start, goal);

        // The path that keeps to the rule the zone was built with is the one to show; the zone joins the boxes either way, so a path in the zone exists.
        bool keepsToZoneRule = true;
        List<EnemyStep>? path = FindPath(preview, zone, flipped, start.Box, goal.Box, keepToZoneRule: true);

        if (path is null)
        {
            keepsToZoneRule = false;
            path = FindPath(preview, zone, flipped, start.Box, goal.Box, keepToZoneRule: false);
        }

        if (path is null)
            return EnemyReachResult.Without(EnemyReachOutcome.Reachable, start, goal);

        int pathLeft = Math.Max(0, path.Count - MaxPathBoxes);

        return new EnemyReachResult(
            EnemyReachOutcome.Reachable,
            start,
            goal,
            [.. path.Take(MaxPathBoxes)],
            pathLeft,
            keepsToZoneRule,
            path.Max(static step => step.Rise),
            -path.Min(static step => step.Rise),
            path.Count(static step => step.Jump),
            path.Count(static step => step.Monkey));
    }

    // A shortest chain of overlaps from one box to another through boxes of the same zone that exist in the flip state; with the zone rule, every step
    // also passes the rule the generator built the zone with, measured from the first box.
    private static List<EnemyStep>? FindPath(PathfindingPreview preview, EnemyZone zone, bool flipped, int start, int goal, bool keepToZoneRule)
    {
        int number = preview.ZoneOf(zone, flipped, start);
        var entered = new Dictionary<int, PathfindingOverlap?> { [start] = null };
        var queue = new Queue<int>();

        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            int box = queue.Dequeue();

            if (box == goal)
                return Steps(preview, entered, goal);

            foreach (PathfindingOverlap overlap in preview.OverlapsOf(box))
            {
                if (entered.ContainsKey(overlap.Box) || !preview.Exists(overlap.Box, flipped) || preview.ZoneOf(zone, flipped, overlap.Box) != number)
                    continue;

                if (keepToZoneRule && !preview.CrossesInZone(zone, start, overlap))
                    continue;

                entered[overlap.Box] = overlap;
                queue.Enqueue(overlap.Box);
            }
        }

        return null;
    }

    private static List<EnemyStep> Steps(PathfindingPreview preview, Dictionary<int, PathfindingOverlap?> entered, int goal)
    {
        var steps = new List<EnemyStep>();

        for (int box = goal; ; )
        {
            PathfindingOverlap? overlap = entered[box];
            PathfindingBox data = preview.Data.Boxes[box];
            int floor = preview.FloorOf(data);

            if (overlap is not PathfindingOverlap step)
            {
                steps.Add(new EnemyStep(box, data, floor, 0, Jump: false, Monkey: false));
                break;
            }

            steps.Add(new EnemyStep(box, data, floor, floor - preview.FloorOf(preview.Data.Boxes[step.From]), step.Jump, step.Monkey));
            box = step.From;
        }

        steps.Reverse();
        return steps;
    }
}
