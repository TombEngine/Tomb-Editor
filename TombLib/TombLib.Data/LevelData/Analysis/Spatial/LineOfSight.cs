#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Analysis.Spatial;

/// <summary>What blocks a line of sight.</summary>
public enum SightBlock
{
    /// <summary>Nothing: the line is clear.</summary>
    None,

    /// <summary>The start is not in the open space of a room.</summary>
    StartNotOpen,

    /// <summary>The end is not in the open space of a room.</summary>
    EndNotOpen,

    /// <summary>A wall, or the wall half of a diagonal wall.</summary>
    Wall,

    /// <summary>A floor.</summary>
    Floor,

    /// <summary>A ceiling.</summary>
    Ceiling
}

/// <summary>The answer of a line of sight.</summary>
/// <param name="Clear">Whether nothing blocks the line.</param>
/// <param name="Block">What blocks it first, or <see cref="SightBlock.None"/>.</param>
/// <param name="BlockedAt">The world point where it is blocked, or <see langword="null"/>.</param>
/// <param name="BlockedIn">The sector of the room the line was in when it was blocked, or <see langword="null"/>.</param>
/// <param name="Length">The length of the line, in world units.</param>
/// <param name="ClearLength">How far the line runs before it is blocked, in world units (the whole length when it is clear).</param>
/// <param name="Rooms">The rooms the line passes through, in order, as far as it runs.</param>
public sealed record SightResult(
    bool Clear,
    SightBlock Block,
    Vector3? BlockedAt,
    RoomCell? BlockedIn,
    float Length,
    float ClearLength,
    IReadOnlyList<Room> Rooms);

/// <summary>
/// Checks whether a straight line between two world points runs through open space only: through the rooms and their portals, past no wall, floor or
/// ceiling. Objects and imported geometry do not block it, which matches the line of sight of the engines.
/// </summary>
/// <remarks>
/// The floors and ceilings are planes over the triangles of their sectors, so the check samples the line where it enters and leaves each sector and where
/// it crosses a diagonal of one: between those points it runs over one plane of each surface, and the samples decide exactly whether it passes.
/// </remarks>
public static class LineOfSight
{
    // A line that ends exactly on a side of a sector is sampled this far inside the sector, in fractions of a sector.
    private const float Inset = 1.0f / 4096.0f;

    // An end of the line that lies exactly on a side of a sector is probed this far inside the sector the line runs through there, in world units.
    private const float SideNudge = Inset * Level.SectorSizeUnit;

    /// <summary>Checks the line between two world points.</summary>
    /// <param name="space">The open space of the level.</param>
    /// <param name="from">The start, in world units, Y up.</param>
    /// <param name="to">The end, in world units, Y up.</param>
    /// <returns>The answer.</returns>
    public static SightResult Check(LevelSpace space, Vector3 from, Vector3 to)
    {
        float length = Vector3.Distance(from, to);
        var rooms = new List<Room>();

        if (space.Probe(InsideToward(to, from)).Place != PointPlace.Open)
            return new SightResult(false, SightBlock.EndNotOpen, to, null, length, 0.0f, rooms);

        PointProbe start = space.Probe(InsideToward(from, to));

        if (start is not { Place: PointPlace.Open, Cell: { } first })
            return new SightResult(false, SightBlock.StartNotOpen, from, start.Cell, length, 0.0f, rooms);

        RoomCell cell = first;
        rooms.Add(cell.Room);

        List<Crossing> crossings = Crossings(from, to);
        float entered = 0.0f;

        foreach (Crossing crossing in crossings)
        {
            // Every sample of the stretch inside the current sector, then the step into the next one.
            foreach (float t in SamplesBetween(from, to, entered, crossing.T, cell.WorldSector))
            {
                Vector3 point = Vector3.Lerp(from, to, t);
                (float u, float v) = FractionsIn(point, cell.WorldSector);

                if (space.Locate(cell, u, v, point.Y) is not { } holder)
                    return Blocked(space, cell, point, u, v, length * t, length, rooms);

                Enter(ref cell, holder, rooms);
            }

            if (crossing.Steps.Length == 0)
                break;

            Vector3 side = Vector3.Lerp(from, to, crossing.T);
            RoomCell? next = StepAcross(space, cell, crossing.Steps);

            if (next is not { } stepped)
                return new SightResult(false, SightBlock.Wall, side, cell, length, length * crossing.T, rooms);

            Enter(ref cell, stepped, rooms);
            entered = crossing.T;
        }

        return new SightResult(true, SightBlock.None, null, null, length, length, rooms);
    }

    // The point to probe for an end of the line. A probe takes a point on a side of a sector into the sector on its positive side, but the line runs
    // through the sector on its negative side when the other end lies that way; the crossings of the line start from the sector the line runs through.
    private static Vector3 InsideToward(Vector3 point, Vector3 other)
    {
        float x = point.X;
        float z = point.Z;

        if (other.X < x && IsOnSide(x))
            x -= SideNudge;

        if (other.Z < z && IsOnSide(z))
            z -= SideNudge;

        return new Vector3(x, point.Y, z);
    }

    private static bool IsOnSide(float coordinate)
    {
        float sectors = coordinate / Level.SectorSizeUnit;
        return MathF.Floor(sectors) == sectors;
    }

    private static void Enter(ref RoomCell cell, RoomCell next, List<Room> rooms)
    {
        if (next.Room != cell.Room)
            rooms.Add(next.Room);

        cell = next;
    }

    private static RoomCell? StepAcross(LevelSpace space, RoomCell cell, Direction[] steps)
    {
        if (steps.Length == 1)
            return space.Step(cell, steps[0]);

        // Through a corner: by either sector beside it.
        if (space.Step(cell, steps[0]) is { } first && space.Step(first, steps[1]) is { } viaFirst)
            return viaFirst;

        return space.Step(cell, steps[1]) is { } second ? space.Step(second, steps[0]) : null;
    }

    private static SightResult Blocked(LevelSpace space, RoomCell cell, Vector3 point, float u, float v, float clearLength, float length, List<Room> rooms)
    {
        SightBlock block;

        if (cell.IsSolidAt(u, v))
            block = SightBlock.Wall;
        else
            block = point.Y < space.ColumnAt(cell, u, v).Floor ? SightBlock.Floor : SightBlock.Ceiling;

        return new SightResult(false, block, point, cell, length, clearLength, rooms);
    }

    private static (float U, float V) FractionsIn(Vector3 point, VectorInt2 sector)
    {
        float u = Math.Clamp(point.X / Level.SectorSizeUnit - sector.X, Inset, 1.0f - Inset);
        float v = Math.Clamp(point.Z / Level.SectorSizeUnit - sector.Y, Inset, 1.0f - Inset);

        return (u, v);
    }

    // The points of the line inside one sector where its height over the floor and under the ceiling must be checked: both ends of the stretch and where
    // it crosses either diagonal of the sector.
    private static IEnumerable<float> SamplesBetween(Vector3 from, Vector3 to, float start, float end, VectorInt2 sector)
    {
        yield return start;

        Vector2 a = new(from.X / Level.SectorSizeUnit - sector.X, from.Z / Level.SectorSizeUnit - sector.Y);
        Vector2 b = new(to.X / Level.SectorSizeUnit - sector.X, to.Z / Level.SectorSizeUnit - sector.Y);
        Vector2 d = b - a;
        var diagonals = new List<float>(2);

        // u = v and u + v = 1, solved for the parameter of the line.
        if (MathF.Abs(d.X - d.Y) > float.Epsilon)
            diagonals.Add((a.Y - a.X) / (d.X - d.Y));

        if (MathF.Abs(d.X + d.Y) > float.Epsilon)
            diagonals.Add((1.0f - a.X - a.Y) / (d.X + d.Y));

        diagonals.Sort();

        foreach (float t in diagonals)
        {
            if (t > start && t < end)
                yield return t;
        }

        yield return end;
    }

    // Where the line crosses the sides of sectors, in order, with the steps to the next sector; the last entry is the end of the line, with no step.
    private static List<Crossing> Crossings(Vector3 from, Vector3 to)
    {
        var crossings = new List<Crossing>();
        AddCrossings(crossings, from.X, to.X, Direction.PositiveX, Direction.NegativeX);
        AddCrossings(crossings, from.Z, to.Z, Direction.PositiveZ, Direction.NegativeZ);

        crossings.Sort(static (first, second) => first.T.CompareTo(second.T));

        // A line through a corner crosses both sides at once: one crossing with two steps.
        var merged = new List<Crossing>(crossings.Count + 1);

        foreach (Crossing crossing in crossings)
        {
            if (merged.Count > 0 && MathF.Abs(merged[^1].T - crossing.T) < 1e-6f)
                merged[^1] = merged[^1] with { Steps = [.. merged[^1].Steps, .. crossing.Steps] };
            else
                merged.Add(crossing);
        }

        merged.Add(new Crossing(1.0f, []));
        return merged;
    }

    private static void AddCrossings(List<Crossing> crossings, float from, float to, Direction up, Direction down)
    {
        float first = from / Level.SectorSizeUnit;
        float last = to / Level.SectorSizeUnit;

        if (first == last)
            return;

        if (last > first)
        {
            for (float side = MathF.Floor(first) + 1.0f; side < last; side++)
                crossings.Add(new Crossing((side - first) / (last - first), [up]));
        }
        else
        {
            // A start on a side is already in the sector below it (InsideToward), so that side is not crossed.
            for (float side = MathF.Ceiling(first) - 1.0f; side > last; side--)
                crossings.Add(new Crossing((side - first) / (last - first), [down]));
        }
    }

    private readonly record struct Crossing(float T, Direction[] Steps);
}
