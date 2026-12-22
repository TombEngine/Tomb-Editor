#nullable enable

using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Analysis.TextViews;

/// <summary>
/// The cells that a map (<see cref="RoomTextMap"/>) draws in its plan, floor and ceiling grids, one sector at a time. A blueprint (<c>RoomBlueprint</c>) compares
/// its cells with these to tell which sectors it changes.
/// </summary>
internal static class MapCells
{
    /// <summary>The symbol of a wall.</summary>
    public const char Wall = '#';

    /// <summary>The symbol of a floor on the plan grid.</summary>
    public const char Floor = '.';

    /// <summary>The symbols of the diagonal walls on the plan grid, by the corner they fill: north-west, north-east, south-west and south-east.</summary>
    public const string DiagonalWalls = "F7LJ";

    /// <summary>Gets the cell of a sector on the plan grid.</summary>
    /// <param name="room">The room.</param>
    /// <param name="letters">The letters of the portals of the room.</param>
    /// <param name="x">The x of the sector.</param>
    /// <param name="z">The z of the sector.</param>
    /// <returns>The cell.</returns>
    public static string Plan(Room room, PortalLetters letters, int x, int z)
    {
        Sector sector = room.Sectors[x, z];

        if (sector.WallPortal is { } wallPortal)
            return letters.Of(wallPortal).ToString();

        if (sector.IsFullWall)
            return Wall.ToString();

        if (sector.Type == SectorType.Wall)
            return DiagonalWallSymbol(sector.Floor.DiagonalSplit).ToString();

        return FloorOpening(room, x, z) is { } floorPortal ? letters.Of(floorPortal).ToString() : Floor.ToString();
    }

    /// <summary>Gets the cell of a sector on the floor or the ceiling grid.</summary>
    /// <param name="room">The room.</param>
    /// <param name="letters">The letters of the portals of the room.</param>
    /// <param name="x">The x of the sector.</param>
    /// <param name="z">The z of the sector.</param>
    /// <param name="floor"><see langword="true"/> for the floor grid, <see langword="false"/> for the ceiling grid.</param>
    /// <returns>The cell.</returns>
    public static string Height(Room room, PortalLetters letters, int x, int z, bool floor)
    {
        Sector sector = room.Sectors[x, z];

        if (sector.WallPortal is { } wallPortal)
            return letters.Of(wallPortal).ToString();

        if (sector.IsFullWall)
            return Wall.ToString();

        if ((floor ? FloorOpening(room, x, z) : CeilingOpening(room, x, z)) is { } portal)
            return letters.Of(portal).ToString();

        SurfaceShape shape = SurfaceShape.Of(floor ? sector.Floor : sector.Ceiling);

        if (sector.Type != SectorType.Wall)
            return ClickText.HeightCell(shape);

        // A diagonal wall shows the floor or the ceiling of its step half, the half that is not wall.
        (int lowest, int highest) = shape.StepHalfRange;
        return ClickText.Range(lowest, highest);
    }

    /// <summary>
    /// Gets the note of a sector on the floor or the ceiling grid when its surface has a detached step half, whose own heights a height cell cannot show.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The x of the sector.</param>
    /// <param name="z">The z of the sector.</param>
    /// <param name="floor"><see langword="true"/> for the floor grid, <see langword="false"/> for the ceiling grid.</param>
    /// <returns>The note, for example <c>x 3, z 2: step half: 1/2</c>, or <see langword="null"/> when the cell is no height cell or the step half is not detached.</returns>
    public static string? StepHalfNote(Room room, int x, int z, bool floor)
    {
        Sector sector = room.Sectors[x, z];

        if (sector.WallPortal is not null || sector.IsFullWall || (floor ? FloorOpening(room, x, z) : CeilingOpening(room, x, z)) is not null)
            return null;

        return StepHalfHeights.Of(floor ? sector.Floor : sector.Ceiling) is { } step ? $"x {x}, z {z}: {ClickText.StepHalf(step)}" : null;
    }

    /// <summary>
    /// Gets the note of a sector whose floor or ceiling opens into another room in only one of its two triangles. The cell shows the letter of the portal, so it cannot show the solid
    /// triangle.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="letters">The letters of the portals of the room.</param>
    /// <param name="x">The x of the sector.</param>
    /// <param name="z">The z of the sector.</param>
    /// <param name="floor"><see langword="true"/> for the floor, <see langword="false"/> for the ceiling.</param>
    /// <returns>The note, or <see langword="null"/> when the sector is not open, or open as a whole.</returns>
    public static string? HalfOpeningNote(Room room, PortalLetters letters, int x, int z, bool floor)
    {
        if ((floor ? FloorOpening(room, x, z) : CeilingOpening(room, x, z)) is not { } portal
            || SurfaceTriangles.Of(room, x, z, floor) is not { Difference: TriangleDifference.Portal } triangles)
        {
            return null;
        }

        (SurfaceTriangle open, SurfaceTriangle solid) = triangles.First.Kind == TriangleKind.Portal ? (triangles.First, triangles.Second) : (triangles.Second, triangles.First);
        string face = triangles.IsOneFace ? "; both are drawn as one face" : string.Empty;

        return $"x {x}, z {z}: portal {letters.Of(portal)} opens only the {HalfName(open.Corner)} half; the {HalfName(solid.Corner)} half is solid at {ClickText.Range(solid.Lowest, solid.Highest)}{face}";
    }

    private static string HalfName(SectorEdge corner)
    {
        return corner switch
        {
            SectorEdge.XnZp => "north-west (xnZp)",
            SectorEdge.XpZp => "north-east (xpZp)",
            SectorEdge.XnZn => "south-west (xnZn)",
            _ => "south-east (xpZn)"
        };
    }

    /// <summary>Gets the symbol of a diagonal wall on the plan grid.</summary>
    /// <param name="split">The diagonal split of the wall, which names the corner it fills.</param>
    /// <returns>The symbol.</returns>
    public static char DiagonalWallSymbol(DiagonalSplit split)
    {
        return split switch
        {
            DiagonalSplit.XnZp => 'F',
            DiagonalSplit.XpZp => '7',
            DiagonalSplit.XnZn => 'L',
            _ => 'J'
        };
    }

    /// <summary>Gets the diagonal split that a symbol in a plan grid stands for.</summary>
    /// <param name="symbol">The symbol.</param>
    /// <returns>The split, or <see cref="DiagonalSplit.None"/> when the symbol is not a diagonal wall.</returns>
    public static DiagonalSplit DiagonalSplitOf(char symbol)
    {
        return symbol switch
        {
            'F' => DiagonalSplit.XnZp,
            '7' => DiagonalSplit.XpZp,
            'L' => DiagonalSplit.XnZn,
            'J' => DiagonalSplit.XpZn,
            _ => DiagonalSplit.None
        };
    }

    /// <summary>Gets the floor portal of a sector when its floor opens into the room below (the heights meet), as the grids draw it.</summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The x of the sector.</param>
    /// <param name="z">The z of the sector.</param>
    /// <returns>The portal, or <see langword="null"/>.</returns>
    public static PortalInstance? FloorOpening(Room room, int x, int z)
    {
        if (room.Sectors[x, z].FloorPortal is not { } portal)
            return null;

        return room.GetFloorRoomConnectionInfo(new VectorInt2(x, z)).AnyType == Room.RoomConnectionType.NoPortal ? null : portal;
    }

    /// <summary>Gets the ceiling portal of a sector when its ceiling opens into the room above (the heights meet), as the grids draw it.</summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The x of the sector.</param>
    /// <param name="z">The z of the sector.</param>
    /// <returns>The portal, or <see langword="null"/>.</returns>
    public static PortalInstance? CeilingOpening(Room room, int x, int z)
    {
        if (room.Sectors[x, z].CeilingPortal is not { } portal)
            return null;

        return room.GetCeilingRoomConnectionInfo(new VectorInt2(x, z)).AnyType == Room.RoomConnectionType.NoPortal ? null : portal;
    }
}
