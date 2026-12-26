#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Analysis.Statistics;

/// <summary>
/// The floors of a level where Lara can stand on dry ground, and what lies beside them in the open: how wide a place is, how long a wall runs straight on, which floors and ceilings are
/// one level piece, and which floors are platforms.
/// </summary>
/// <remarks>Everything is read at the middle of a sector from <see cref="LevelSpace"/>, so rooms that a portal joins are one space.</remarks>
internal sealed class FloorPlaces
{
    // What is beside a place is looked for at this height above its floor, so that a low step is no wall.
    private const float LookHeight = 2.0f * Level.FullClickHeight;

    // A floor and the ceiling below it that lie further apart are two storeys with solid ground between them, and no platform.
    private const float ThickestPlatform = 8.0f * Level.FullClickHeight;

    private const float Middle = 0.5f;

    private readonly LevelSpace _space;
    private readonly Dictionary<RoomCell, FloorPlace> _byCell;

    /// <summary>Initializes a new instance of the <see cref="FloorPlaces"/> class.</summary>
    /// <param name="space">The space of the level.</param>
    public FloorPlaces(LevelSpace space)
    {
        _space = space;
        _byCell = space.Rooms.SelectMany(PlacesOf).ToDictionary(static place => place.Cell);
        All = [.. _byCell.Values.Where(static place => place.IsFloor)];
    }

    /// <summary>Gets the places where Lara can stand on dry ground, room by room.</summary>
    public IReadOnlyList<FloorPlace> All { get; }

    /// <summary>Gets the place next to a place that is open to it a little above its floor.</summary>
    /// <param name="place">The place.</param>
    /// <param name="direction">The direction, one of the four axis directions.</param>
    /// <returns>The place, which can be under water, or <see langword="null"/> for a wall, a high ledge or a ceiling that is too low.</returns>
    public FloorPlace? Beside(FloorPlace place, Direction direction)
        => Beside(place, direction, place.Column.Floor + LookHeight);

    /// <summary>Gets how wide a place is: the sectors that are open in a straight line across it, in the narrower of the two axes.</summary>
    /// <param name="place">The place.</param>
    /// <returns>The width, in sectors.</returns>
    public int WidthOf(FloorPlace place)
        => Math.Min(LengthOf(place, Direction.PositiveX), LengthOf(place, Direction.PositiveZ));

    /// <summary>Gets the length of the straight walls beside the places.</summary>
    /// <returns>For each wall a place in front of it and its length, in sectors.</returns>
    public IEnumerable<(FloorPlace Place, int Length)> Walls()
    {
        foreach (Direction side in LevelSpace.AxisDirections)
        {
            HashSet<FloorPlace> before = [.. All.Where(place => Beside(place, side) is null)];

            foreach (FloorPlace place in All)
            {
                if (!before.Remove(place))
                    continue;

                Direction along = side is Direction.PositiveX or Direction.NegativeX ? Direction.PositiveZ : Direction.PositiveX;

                yield return (place, 1 + Follow(place, along) + Follow(place, LevelSpace.Opposite(along)));
            }

            // The places that go on along the same wall, which are then done.
            int Follow(FloorPlace start, Direction along)
            {
                int length = 0;

                for (FloorPlace? next = Beside(start, along); next is not null && before.Remove(next); next = Beside(next, along))
                    length++;

                return length;
            }
        }
    }

    /// <summary>Gets the pieces of floor or ceiling that are level and joined at one height. A sector that slopes is a piece of its own.</summary>
    /// <param name="ofCeiling">Whether to take the ceilings instead of the floors.</param>
    /// <returns>The places of each piece.</returns>
    public IEnumerable<IReadOnlyList<FloorPlace>> LevelPieces(bool ofCeiling)
    {
        var done = new HashSet<FloorPlace>();

        foreach (FloorPlace start in All)
        {
            if (!done.Add(start))
                continue;

            var piece = new List<FloorPlace> { start };

            for (int index = 0; index < piece.Count; index++)
            {
                FloorPlace place = piece[index];

                if (!IsLevel(place))
                    continue;

                foreach (Direction direction in LevelSpace.AxisDirections)
                {
                    if (Beside(place, direction) is { IsFloor: true } next && IsLevel(next) && HeightOf(next) == HeightOf(place) && done.Add(next))
                        piece.Add(next);
                }
            }

            yield return piece;
        }

        bool IsLevel(FloorPlace place)
            => ofCeiling ? place.HasLevelCeiling : place.HasLevelFloor;

        float HeightOf(FloorPlace place)
            => ofCeiling ? place.Column.Ceiling : place.Column.Floor;
    }

    /// <summary>
    /// Gets the floors that are platforms: a place lies below them, at most a few clicks of solid ground are between, and from one side the space above and the space below are the same.
    /// </summary>
    /// <returns>The places on the platforms.</returns>
    public IEnumerable<FloorPlace> Platforms()
    {
        foreach (IGrouping<VectorInt2, FloorPlace> column in _byCell.Values.GroupBy(static place => place.Cell.WorldSector))
        {
            FloorPlace[] upward = [.. column.OrderBy(static place => place.Column.Floor)];

            for (int index = 1; index < upward.Length; index++)
            {
                FloorPlace lower = upward[index - 1];
                FloorPlace upper = upward[index];
                float thickness = upper.Column.Floor - lower.Column.Ceiling;

                if (upper.IsFloor && thickness is >= 0.0f and <= ThickestPlatform && LevelSpace.AxisDirections.Any(direction => IsOpenBeside(lower, upper, direction)))
                    yield return upper;
            }
        }
    }

    private bool IsOpenBeside(FloorPlace lower, FloorPlace upper, Direction direction)
    {
        float underTheCeiling = Math.Max(lower.Column.Floor, lower.Column.Ceiling - Level.FullClickHeight);

        return Beside(lower, direction, underTheCeiling) is { } open && open == Beside(upper, direction, upper.Column.Floor + LookHeight);
    }

    private IEnumerable<FloorPlace> PlacesOf(Room room)
    {
        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                var cell = new RoomCell(room, x, z);

                if (cell.Sector.WallPortal is not null || cell.IsSolidAt(Middle, Middle))
                    continue;

                ColumnSpan column = _space.ColumnAt(cell, Middle, Middle);

                // An opening in the floor belongs to the floor below it.
                if (column.FloorCell == cell)
                    yield return new FloorPlace(column);
            }
        }
    }

    private int LengthOf(FloorPlace place, Direction direction)
    {
        float height = place.Column.Floor + LookHeight;

        return 1 + Count(direction) + Count(LevelSpace.Opposite(direction));

        int Count(Direction toward)
        {
            int length = 0;

            for (FloorPlace? next = Beside(place, toward, height); next is not null; next = Beside(next, toward, height))
                length++;

            return length;
        }
    }

    private FloorPlace? Beside(FloorPlace place, Direction direction, float height)
    {
        if (_space.Locate(place.Cell, Middle, Middle, height) is not { } from || _space.Step(from, direction) is not { } next || next.IsSolidAt(Middle, Middle))
            return null;

        ColumnSpan column = _space.ColumnAt(next, Middle, Middle);

        return height >= column.Floor && height <= column.Ceiling ? _byCell.GetValueOrDefault(column.FloorCell) : null;
    }
}
