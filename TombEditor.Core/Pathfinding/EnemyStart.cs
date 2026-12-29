using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Pathfinding;

/// <summary>
/// Finds the sector whose box the game takes for an enemy: the one in the room of the enemy. That is the room behind a doorway, and the room below when the enemy is over an opening, because it falls or swims
/// down. It stays in the room above when it stands on the solid half of the sector or on a bridge, or when the floor below is so near that the game looks for the room over the opening
/// (<see cref="EnemyRules.RoomLookupHeight"/>).
/// </summary>
internal static class EnemyStart
{
    /// <summary>Gets the sector where the search for an enemy starts.</summary>
    /// <param name="room">The room of the enemy, as it is with the flip maps that are on.</param>
    /// <param name="position">The position of the enemy in its room.</param>
    /// <param name="limits">The limits of the enemy, which say whether it swims.</param>
    /// <param name="flipped">Whether the flip maps are on.</param>
    /// <returns>The sector.</returns>
    public static SectorPlace Of(Room room, Vector3 position, EnemyLimits limits, bool flipped)
    {
        var sector = new VectorInt2((int)MathF.Floor(position.X / Level.SectorSizeUnit), (int)MathF.Floor(position.Z / Level.SectorSizeUnit));
        SectorPlace place = new SectorPlace(room, sector).BehindDoorway(flipped);

        // The level file has whole units.
        int x = (int)MathF.Round(position.X) - sector.X * (int)Level.SectorSizeUnit;
        int z = (int)MathF.Round(position.Z) - sector.Y * (int)Level.SectorSizeUnit;

        List<SectorPlace> column = GetColumn(place, x, z, flipped);
        float feet = Math.Max(FloorAt(column[^1], x, z), BridgeUnder(column, limits, HeightOf(room, position), x, z) ?? float.MinValue);
        float lookup = feet + LookupHeight(room.Level.Settings.Engine.Enemies, limits);

        // From the highest room down, the one whose opening is under the height that the game looks at.
        foreach (SectorPlace candidate in column.SkipLast(1))
        {
            if (lookup > OpeningOf(candidate))
                return candidate;
        }

        return column[^1];
    }

    private static int LookupHeight(EnemyRules rules, EnemyLimits limits)
        => Swims(limits) ? rules.RoomLookupHeightOfSwimmers : rules.RoomLookupHeight;

    private static bool Swims(EnemyLimits limits)
        => limits.Habitat is EnemyHabitat.Water or EnemyHabitat.LandAndWater;

    // The rooms that are open to each other at a point, from the highest to the one with the floor. The portals of a damaged level can lead round in a circle.
    private static List<SectorPlace> GetColumn(SectorPlace place, int x, int z, bool flipped)
    {
        for (int left = Level.MaxNumberOfRooms; left > 0 && place.Above(flipped) is { } above && IsOpenUnder(above, x, z); left--)
            place = above;

        List<SectorPlace> column = [place];

        for (int left = Level.MaxNumberOfRooms; left > 0 && IsOpenUnder(place, x, z); left--)
        {
            place = place.Below(flipped);
            column.Add(place);
        }

        return column;
    }

    // The halves of a diagonal step have a height each. An enemy in the middle of the sector is on the diagonal, so it is read a bit beside it, in the half that the game takes.
    private static float FloorAt(SectorPlace place, int x, int z)
    {
        var cell = new RoomCell(place.Room, place.Sector.X, place.Sector.Y);
        DiagonalSplit split = cell.Floor.DiagonalSplit;
        float beside = 0.0f;

        if (split != DiagonalSplit.None)
            beside = IsAtLowX(place, split is DiagonalSplit.XnZp or DiagonalSplit.XpZn, x, z) ? -0.01f : 0.01f;

        return cell.FloorAt((x + beside) / Level.SectorSizeUnit, z / Level.SectorSizeUnit);
    }

    // The solid half of a sector is higher than the open one, and a ghost block can move both.
    private static float OpeningOf(SectorPlace place)
        => place.Room.WorldPos.Y + new RoomCell(place.Room, place.Sector.X, place.Sector.Y).Floor.Min;

    // Asks for the half that the enemy is over. An object that was just placed is in the middle of its sector, so it matters whose the diagonal is.
    private static bool IsOpenUnder(SectorPlace place, int x, int z)
    {
        RoomConnectionType opening = place.Opening;

        // Without triangles in the floor data the whole sector is open.
        if (opening is RoomConnectionType.NoPortal or RoomConnectionType.FullPortal || !place.Room.Level.Settings.Engine.Sectors.HasTriangles)
            return opening != RoomConnectionType.NoPortal;

        return IsAtLowX(place, opening is RoomConnectionType.TriangularPortalXnZp or RoomConnectionType.TriangularPortalXpZn, x, z)
            == (opening is RoomConnectionType.TriangularPortalXnZn or RoomConnectionType.TriangularPortalXnZp);
    }

    // Tells whether the game takes the half at the lower X for a point, which matters on the diagonal itself.
    private static bool IsAtLowX(SectorPlace place, bool isDiagonalXEqualsZ, int x, int z)
        => isDiagonalXEqualsZ
            ? x < z || (x == z && !place.Room.Level.Settings.Engine.Sectors.HasDiagonalXEqualsZAtHighX)
            : x + z <= Level.SectorSizeUnit;

    // The height of the highest bridge that carries the enemy: one with its surface at the enemy or under it. The bridge can be an object of any of the rooms. TombEngine looks from the middle of the body, which
    // is over the high edge of a ramp that is not steep, so there the height of the object counts. A swimmer does not stand on the ramp, and the other engines look from so near the feet that it is the surface.
    private static int? BridgeUnder(List<SectorPlace> column, EnemyLimits limits, int height, int x, int z)
        => column.Max(place => BridgesAt(place).Select(bridge => GetHeights(place.Room, bridge, limits, x, z)).Where(heights => heights.Surface <= height).Max(heights => (int?)heights.Counted));

    private static (int Surface, int Counted) GetHeights(Room room, MoveableInstance bridge, EnemyLimits limits, int x, int z)
    {
        LevelSettings settings = room.Level.Settings;
        int top = HeightOf(room, bridge.Position);
        int surface = top - Bridges.DropAt(settings, bridge, x, z);

        return (surface, settings.Engine.Objects.HasBridgesOfAnyAngle && !Swims(limits) ? top : surface);
    }

    // The objects of a room stay where they are when its flip room is shown.
    private static IEnumerable<MoveableInstance> BridgesAt(SectorPlace place)
        => place.Room.Objects.Concat(place.Room.AlternateBaseRoom?.Objects ?? []).OfType<MoveableInstance>()
            .Where(moveable => moveable.SectorPosition == place.Sector && Bridges.IsBridge(place.Room.Level.Settings.GameVersion, moveable));

    // The level file has whole units.
    private static int HeightOf(Room room, Vector3 position)
        => (int)MathF.Round(room.WorldPos.Y + position.Y);
}
