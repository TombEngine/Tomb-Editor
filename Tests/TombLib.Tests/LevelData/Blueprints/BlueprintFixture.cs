using System.Globalization;
using System.Text;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.TextViews;
using TombLib.LevelData.Blueprints;
using TombLib.LevelData.SectorEnums;

namespace TombLib.Tests.LevelData.Blueprints;

/// <summary>
/// The level that the blueprint tests build on: a hall (slot 0) with an inner wall, the four diagonal walls, slopes, heights below zero and between clicks
/// and a sloped ceiling, a portal in its west wall to an annex (slot 1) and a floor portal to a cellar (slot 2) whose ceiling meets the floor of the hall.
/// Every shape of the hall can be written in a blueprint, so a blueprint of its map builds the same hall.
/// </summary>
internal static class BlueprintFixture
{
    /// <summary>The slot of the hall.</summary>
    public const int HallSlot = 0;

    /// <summary>Builds the level.</summary>
    /// <param name="withHall">Whether to build the hall; without it the annex and the cellar wait for a hall built from a blueprint.</param>
    /// <returns>The level, the hall (or <see langword="null"/>), the annex and the cellar.</returns>
    public static (Level Level, Room? Hall, Room Annex, Room Cellar) Build(bool withHall = true)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder annex = builder.AddRoom("Annex", 4, 7, new VectorInt3(-2, 0, 0), slot: 1);
        RoomBuilder cellar = builder.AddRoom("Cellar", 8, 7, new VectorInt3(0, -3072, 0), slot: 2, ceiling: 3072);

        if (!withHall)
            return (builder.Build(), null, annex.Room, cellar.Room);

        RoomBuilder hall = builder.AddRoom("Hall", 8, 7, slot: HallSlot);

        hall.Walls(new RectangleInt2(5, 1, 5, 1))
            .DiagonalWall(1, 5, DiagonalSplit.XnZp)
            .DiagonalWall(6, 5, DiagonalSplit.XpZp)
            .DiagonalWall(1, 1, DiagonalSplit.XnZn)
            .DiagonalWall(6, 4, DiagonalSplit.XpZn)
            .FloorSlope(new RectangleInt2(2, 1, 3, 1), Direction.PositiveX, 256)
            .FloorSlope(new RectangleInt2(4, 5, 4, 5), Direction.NegativeZ, 512)
            .Floor(new RectangleInt2(4, 3, 4, 3), 384)
            .Floor(new RectangleInt2(5, 3, 5, 3), -512)
            .CeilingSlope(new RectangleInt2(2, 4, 3, 4), Direction.PositiveZ, 256, 3072);

        hall.Portal(new RectangleInt2(0, 2, 0, 4), PortalDirection.WallNegativeX, annex.Room);
        hall.Portal(new RectangleInt2(2, 2, 3, 3), PortalDirection.Floor, cellar.Room);

        return (builder.Build(), hall.Room, annex.Room, cellar.Room);
    }

    /// <summary>Writes the plan, floor and ceiling grids of the map of a room as a blueprint, the way an agent copies them from rooms.map.</summary>
    /// <param name="room">The room.</param>
    /// <param name="window">The sectors to write, or <see langword="null"/> for the whole room.</param>
    /// <returns>The text.</returns>
    public static string BlueprintOf(Room room, RectangleInt2? window = null)
        => Text(RoomTextMap.Render(room, window, [RoomMapLayer.Plan, RoomMapLayer.Floor, RoomMapLayer.Ceiling]));

    /// <summary>Replaces one cell of a grid of a blueprint and writes its lines with one space between cells, as an agent may.</summary>
    /// <param name="text">The blueprint.</param>
    /// <param name="grid">The name of the grid.</param>
    /// <param name="x">The x of the cell.</param>
    /// <param name="z">The z of the cell.</param>
    /// <param name="cell">The new cell.</param>
    /// <returns>The edited blueprint.</returns>
    public static string SetCell(string text, string grid, int x, int z, string cell)
    {
        string[][] lines = [.. Normalize(text).Split('\n').Select(static line => line.Split(' '))];
        int header = Array.FindIndex(lines, line => line.Length == 1 && line[0] == grid);
        int column = Array.IndexOf(lines[header + 1], x.ToString(CultureInfo.InvariantCulture));
        int row = Array.FindIndex(lines, header + 2, line => line[0] == z.ToString(CultureInfo.InvariantCulture));

        lines[row][column] = cell;

        return string.Join('\n', lines.Select(static line => string.Join(' ', line)));
    }

    /// <summary>Writes a blueprint with one space between cells and no blank lines, so two texts compare by their cells.</summary>
    /// <param name="text">The blueprint.</param>
    /// <returns>The text.</returns>
    public static string Normalize(string text)
    {
        IEnumerable<string> lines = text.Split('\n')
            .Select(static line => string.Join(' ', line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)))
            .Where(static line => line.Length > 0);

        return string.Join('\n', lines);
    }

    /// <summary>Writes the grids of a map as a blueprint.</summary>
    /// <param name="map">The map.</param>
    /// <returns>The text: each grid name on a line, then its rows.</returns>
    public static string Text(RoomMapView map)
    {
        var text = new StringBuilder();

        foreach (TextLayer layer in map.Layers)
        {
            text.Append(layer.Name).Append('\n');

            foreach (string row in layer.Rows)
                text.Append(row).Append('\n');
        }

        return text.ToString();
    }
}
