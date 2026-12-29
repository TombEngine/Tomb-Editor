#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>A rope or a pole that Lara holds on to, climbs, and jumps off again in any direction.</summary>
/// <param name="cell">The sector that it is in.</param>
/// <param name="x">Its place on X, in world sectors.</param>
/// <param name="z">Its place on Z, in world sectors.</param>
/// <param name="bottom">The world height of its lower end, Y up.</param>
/// <param name="top">The world height of its upper end.</param>
/// <param name="gap">How far from it an edge may be for her to get there, in sectors.</param>
internal sealed class Perch(RoomCell cell, float x, float z, float bottom, float top, float gap)
{
    // The 24 segments of 128 units of a rope (rope.cpp of TombEngine).
    private const float RopeLength = 24 * 128.0f;

    public RoomCell Cell { get; } = cell;

    public float Bottom { get; } = bottom;

    public float Top { get; } = top;

    public float Gap { get; } = gap;

    public bool IsReached { get; set; }

    /// <summary>Tells whether another one, in the level with other flip maps, is the same rope or pole at a height that both have.</summary>
    public bool Meets(Perch other)
        => other.X == X && other.Z == Z && other.Bottom <= Top && other.Top >= Bottom;

    /// <summary>Gets the distance to another one, in sectors.</summary>
    public float DistanceTo(Perch other)
        => MathF.Sqrt(Square(other.X - X) + Square(other.Z - Z));

    /// <summary>Gets the distance to the nearest edge of a world sector, in sectors; zero for the one that it is in.</summary>
    public float DistanceTo(VectorInt2 sector)
        => MathF.Sqrt(Square(Outside(X, sector.X)) + Square(Outside(Z, sector.Y)));

    /// <summary>Gets the point of a world sector that is nearest, as fractions of the sector.</summary>
    public (float U, float V) NearestPointOf(VectorInt2 sector)
        => (Math.Clamp(X - sector.X, 0.0f, 1.0f), Math.Clamp(Z - sector.Y, 0.0f, 1.0f));

    private float X { get; } = x;

    private float Z { get; } = z;

    /// <summary>Reads the ropes and the poles of a level.</summary>
    /// <param name="space">The space of the level.</param>
    /// <param name="moveables">The objects.</param>
    /// <param name="profile">The movement limits.</param>
    /// <returns>The ropes and the poles that are in the open space. A rope hangs from the ceiling over the object (<c>InitializeRope</c> of TombEngine); a pole is taken as going from the floor to the ceiling.</returns>
    public static IEnumerable<Perch> Read(LevelSpace space, IEnumerable<(MoveableInstance Moveable, string SlotName)> moveables, MovementProfile profile)
    {
        foreach ((MoveableInstance moveable, string slotName) in moveables)
        {
            bool isRope = slotName is "ROPE" or "FIREROPE";

            if (!isRope && slotName != "POLEROPE" || moveable.Room is not { } home)
                continue;

            VectorInt2 sector = moveable.SectorPosition;

            if (space.CellOf(space.VersionOf(home), sector.X, sector.Y) is not { } cell)
                continue;

            float x = moveable.Position.X / Level.SectorSizeUnit;
            float z = moveable.Position.Z / Level.SectorSizeUnit;
            ColumnSpan column = space.ColumnAt(cell, x - sector.X, z - sector.Y);
            float bottom = isRope ? Math.Max(column.Ceiling - RopeLength, column.Floor) : column.Floor;

            yield return new Perch(cell, home.Position.X + x, home.Position.Z + z, bottom, column.Ceiling, isRope ? profile.RopeGap : profile.PoleGap);
        }
    }

    // How far a position is outside of the unit that starts at a whole number.
    private static float Outside(float position, int start)
        => position < start ? start - position : Math.Max(position - start - 1.0f, 0.0f);

    private static float Square(float value)
        => value * value;
}

/// <summary>A tight rope: Lara walks from the one of its two objects to the other.</summary>
/// <param name="From">The place at one end.</param>
/// <param name="To">The place at the other end.</param>
internal sealed record TightRope(RoomCell From, RoomCell To)
{
    /// <summary>Tells whether another one, in the level with other flip maps, goes between the same two sectors.</summary>
    public bool IsAlong(TightRope other)
        => (From.WorldSector, To.WorldSector) == (other.From.WorldSector, other.To.WorldSector) || (From.WorldSector, To.WorldSector) == (other.To.WorldSector, other.From.WorldSector);

    /// <summary>
    /// Pairs the objects of the tight ropes of a level: those that lie in one line along the way they face, at the same height. She gets on at the one and off at the other, which faces the same way or back
    /// (<c>lara_as_tightrope_walk</c> and <c>TightropeCollision</c> of TombEngine).
    /// </summary>
    /// <param name="moveables">The objects of the level.</param>
    /// <param name="placeOf">Gives the place of an object.</param>
    /// <returns>The ropes, each in both directions.</returns>
    public static IEnumerable<TightRope> Read(IEnumerable<(MoveableInstance Moveable, string SlotName)> moveables, Func<MoveableInstance, RoomCell?> placeOf)
    {
        var ends = new List<(RoomCell Place, bool AlongX)>();

        foreach ((MoveableInstance moveable, string slotName) in moveables)
        {
            if (slotName == "TIGHT_ROPE" && placeOf(moveable) is { } place)
                ends.Add((place, DoorBlock.SideOf(moveable.RotationY) is Direction.PositiveX or Direction.NegativeX));
        }

        return from first in ends
               from second in ends
               let offset = second.Place.WorldSector - first.Place.WorldSector
               where first.AlongX == second.AlongX && (first.AlongX ? offset.Y == 0 && offset.X != 0 : offset.X == 0 && offset.Y != 0)
                   && Math.Abs(first.Place.FloorAt(0.5f, 0.5f) - second.Place.FloorAt(0.5f, 0.5f)) < Level.FullClickHeight
               select new TightRope(first.Place, second.Place);
    }
}
