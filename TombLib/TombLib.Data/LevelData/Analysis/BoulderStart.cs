#nullable enable

using System;
using System.Numerics;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorCollision;

namespace TombLib.LevelData.Analysis;

/// <summary>
/// Tells whether a boulder that rolls the way it is turned starts at all, by the rule of its control routine: the game looks at one point ahead of it and switches it off in the frame in which it
/// starts when the floor there is higher, or when it is a wall or too low for the boulder.
/// </summary>
public static class BoulderStart
{
    // Equal floors may differ by this much after the sums. A floor that is higher by any more stops the boulder.
    private const float Same = 0.05f;

    // In TR3, a boulder in the air moves up by this much in the first frame of its fall.
    private const float FirstRise = 4.0f;

    /// <summary>Gives the point that a boulder looks at.</summary>
    /// <param name="position">The position of the boulder in its room.</param>
    /// <param name="direction">The direction that it is turned to in X and Z, with a length of 1.</param>
    /// <param name="boulder">What it looks at, fitted to its model.</param>
    /// <returns>The point in X and Z of the room.</returns>
    public static Vector2 GetPointAhead(Vector3 position, Vector2 direction, Boulder boulder)
        => new Vector2(MathF.Round(position.X), MathF.Round(position.Z)) + (direction * boulder.Ahead.GetValueOrDefault());

    /// <summary>Tells whether a boulder starts.</summary>
    /// <param name="space">The rooms, with the flip maps that are on.</param>
    /// <param name="room">The room of the boulder.</param>
    /// <param name="position">The position of the boulder in its room.</param>
    /// <param name="ground">The height that it lies on or falls to, in its room.</param>
    /// <param name="direction">The direction that it is turned to in X and Z, with a length of 1.</param>
    /// <param name="boulder">What it looks at, fitted to its model.</param>
    /// <returns><see langword="false"/> when the game stops it at once.</returns>
    public static bool Rolls(LevelSpace space, Room room, Vector3 position, float ground, Vector2 direction, Boulder boulder)
    {
        Vector2 sectors = GetPointAhead(position, direction, boulder) / Level.SectorSizeUnit;
        var sector = new VectorInt2((int)MathF.Floor(sectors.X), (int)MathF.Floor(sectors.Y));
        Vector2 fraction = sectors - new Vector2(sector.X, sector.Y);

        if (space.CellBeyond(room, sector) is not { } cell || cell.IsSolidAt(fraction.X, fraction.Y))
            return false;

        ColumnSpan ahead = space.ColumnAt(cell, fraction.X, fraction.Y);
        float floor = ahead.Floor - room.WorldPos.Y;
        float ceiling = ahead.Ceiling - room.WorldPos.Y;

        if (floor > ground + Same)
            return false;

        float bottom = boulder.Headroom switch
        {
            BoulderHeadroom.AboveItsFloor => ground,
            BoulderHeadroom.AboveItself => IsPutDown(room, position, ground) ? ground : position.Y + FirstRise,
            BoulderHeadroom.AboveTheFloorAhead => floor,
            _ => float.NegativeInfinity
        };

        return ceiling + Same >= bottom + boulder.Height.GetValueOrDefault() && (boulder.Headroom is BoulderHeadroom.None || ceiling + Same >= ground);
    }

    // TR3 puts a boulder down that is at most one click over the ground, before it looks ahead. The boulder has moved up by then, unless it starts no higher than its sector is in the level
    // file: the height that the game knows first, which is the surface for a boulder on water.
    private static bool IsPutDown(Room room, Vector3 position, float ground)
    {
        var sector = new VectorInt2((int)MathF.Floor(position.X / Level.SectorSizeUnit), (int)MathF.Floor(position.Z / Level.SectorSizeUnit));
        bool rises = room.GetSectorTry(sector) is null
            || position.Y > (RoomSectorShape.ReadFloor(room, sector, SectorShapeRules.Classic).GetSectorHeight(isCeiling: false) * Level.FullClickHeight) + Same;

        return position.Y + (rises ? FirstRise : 0.0f) - ground <= Level.FullClickHeight + Same;
    }
}
