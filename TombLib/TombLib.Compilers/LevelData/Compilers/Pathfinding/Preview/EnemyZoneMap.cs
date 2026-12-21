#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.TextViews;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Compilers.Pathfinding.Preview;

/// <summary>
/// Draws where a kind of enemy can walk in a room as a grid of the top-down text map (<see cref="RoomTextMap"/>): one cell per sector, the same rows,
/// columns and size limit, and a symbol for each zone of the enemy, so sectors with the same symbol are reachable from each other by that enemy.
/// </summary>
public static class EnemyZoneMap
{
    /// <summary>The symbol of a wall, where no enemy stands.</summary>
    public const char Wall = '#';

    /// <summary>The symbol of a sector of a wall portal, whose box is in the room beyond.</summary>
    public const char WallPortal = ':';

    /// <summary>The symbol of a floor that is in no box, where no enemy stands.</summary>
    public const char NoBox = '-';

    /// <summary>The symbol of the zones after the last letter.</summary>
    public const char More = '?';

    private const string Symbols = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

    /// <summary>Draws the zones of a kind of enemy in a room.</summary>
    /// <param name="preview">The pathfinding data of the level.</param>
    /// <param name="room">The room whose sectors to draw: a flip room for its own sectors.</param>
    /// <param name="window">The sectors to draw, in the coordinates of the room, or <see langword="null"/> for the whole room. An area larger than <see cref="RoomTextMap.MaxSide"/> on a side is cut as the text map cuts it.</param>
    /// <param name="zone">The kind of enemy, one of <see cref="PathfindingPreview.Zones"/>.</param>
    /// <param name="flipped">Whether the flip maps are on.</param>
    /// <param name="laraZone">The zone of Lara's place for this kind of enemy, or <see langword="null"/>; the legend and the areas mark it.</param>
    /// <returns>The grid with its legend and the zones it shows.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The window is empty or not inside the room.</exception>
    public static EnemyZoneMapView Render(PathfindingPreview preview, Room room, RectangleInt2? window, EnemyZone zone, bool flipped, int? laraZone = null)
    {
        RectangleInt2 asked = window ?? room.LocalArea;

        if (asked.X0 > asked.X1 || asked.Y0 > asked.Y1 || !room.LocalArea.Contains(asked))
            throw new ArgumentOutOfRangeException(nameof(window), asked, $"The area must be a non-empty part of the room {room.Name}, which has the sectors {room.LocalArea}.");

        int side = RoomTextMap.MaxSide;
        var area = new RectangleInt2(asked.X0, asked.Y0, Math.Min(asked.X1, asked.X0 + side - 1), Math.Min(asked.Y1, asked.Y0 + side - 1));
        int[] columns = [.. Enumerable.Range(area.X0, area.X1 - area.X0 + 1)];
        int[] rows = [.. Enumerable.Range(area.Y0, area.Y1 - area.Y0 + 1).Reverse()];

        // The box of every sector of the area, or no box; the zones of the boxes get their symbols in the order of their numbers.
        var boxes = new int[columns.Length, rows.Length];
        var zones = new SortedDictionary<int, List<int>>();

        for (int column = 0; column < columns.Length; column++)
        {
            for (int row = 0; row < rows.Length; row++)
            {
                int box = preview.BoxAt(room, columns[column], rows[row]);

                if (box != PathfindingData.NoBox && !preview.Exists(box, flipped))
                    box = PathfindingData.NoBox;

                boxes[column, row] = box;

                if (box == PathfindingData.NoBox)
                    continue;

                int number = preview.ZoneOf(zone, flipped, box);

                if (!zones.TryGetValue(number, out List<int>? zoneBoxes))
                    zones[number] = zoneBoxes = [];

                if (!zoneBoxes.Contains(box))
                    zoneBoxes.Add(box);
            }
        }

        Dictionary<int, char> symbols = zones.Keys.Select((number, index) => (number, symbol: index < Symbols.Length ? Symbols[index] : More))
            .ToDictionary(static entry => entry.number, static entry => entry.symbol);

        var used = new HashSet<char>();
        IReadOnlyList<string> lines = TextGrid.Render("z\\x", columns, rows, (row, column) =>
        {
            char symbol = CellOf(room, columns[column], rows[row], boxes[column, row], number => symbols[number], preview, zone, flipped);

            used.Add(symbol);
            return symbol.ToString();
        });

        List<EnemyZoneMapArea> areas = [.. zones.Select(entry => Describe(preview, room, area, columns, rows, boxes, entry.Key, symbols[entry.Key], entry.Value, zone, flipped, laraZone))];
        var layer = new TextLayer(Name(zone), lines, Legend(used, areas, zone, laraZone));
        string? cut = area == asked ? null : DescribeCut(room, asked, area);

        return new EnemyZoneMapView(area, cut, layer, areas);
    }

    /// <summary>Gets the name of the grid of a kind of enemy, as the answers name it: the kind in lower case followed by <c>Zones</c>, for example <c>basicZones</c>.</summary>
    /// <param name="zone">The kind of enemy.</param>
    public static string Name(EnemyZone zone)
        => char.ToLowerInvariant(zone.ToString()[0]) + zone.ToString()[1..] + "Zones";

    private static char CellOf(Room room, int x, int z, int box, Func<int, char> symbolOf, PathfindingPreview preview, EnemyZone zone, bool flipped)
    {
        if (box != PathfindingData.NoBox)
            return symbolOf(preview.ZoneOf(zone, flipped, box));

        Sector sector = room.Sectors[x, z];

        if (sector.WallPortal is not null)
            return WallPortal;

        return sector.Type == SectorType.Floor ? NoBox : Wall;
    }

    private static EnemyZoneMapArea Describe(PathfindingPreview preview, Room room, RectangleInt2 area, int[] columns, int[] rows, int[,] boxes, int number, char symbol,
        List<int> zoneBoxes, EnemyZone zone, bool flipped, int? laraZone)
    {
        var cells = new bool[columns.Length, rows.Length];
        int count = 0;

        for (int column = 0; column < columns.Length; column++)
        {
            for (int row = 0; row < rows.Length; row++)
            {
                int box = boxes[column, row];

                if (box != PathfindingData.NoBox && preview.ZoneOf(zone, flipped, box) == number)
                {
                    cells[column, row] = true;
                    count++;
                }
            }
        }

        PathfindingBox[] used = [.. zoneBoxes.Select(box => preview.Data.Boxes[box])];

        return new EnemyZoneMapArea(
            symbol,
            number,
            Rectangles(cells, columns, rows),
            count,
            used.Min(preview.FloorOf),
            used.Max(preview.FloorOf),
            used.Any(static box => box.Slope),
            used.Any(static box => box.Water),
            laraZone == number);
    }

    // Covers the marked cells with rectangles, each as wide on X and then as long on Z as the cells allow, from the lowest corner of the area.
    private static IReadOnlyList<RectangleInt2> Rectangles(bool[,] cells, int[] columns, int[] rows)
    {
        // The rows of the grid run from the highest z down; this walks them from the lowest z up.
        int width = columns.Length;
        int depth = rows.Length;
        var taken = new bool[width, depth];
        var rectangles = new List<RectangleInt2>();

        for (int row = depth - 1; row >= 0; row--)
        {
            for (int column = 0; column < width; column++)
            {
                if (!cells[column, row] || taken[column, row])
                    continue;

                int lastColumn = column;

                while (lastColumn + 1 < width && cells[lastColumn + 1, row] && !taken[lastColumn + 1, row])
                    lastColumn++;

                int lastRow = row;

                while (lastRow - 1 >= 0 && RowIsFree(cells, taken, column, lastColumn, lastRow - 1))
                    lastRow--;

                for (int x = column; x <= lastColumn; x++)
                {
                    for (int z = lastRow; z <= row; z++)
                        taken[x, z] = true;
                }

                rectangles.Add(new RectangleInt2(columns[column], rows[row], columns[lastColumn], rows[lastRow]));
            }
        }

        return rectangles;
    }

    private static bool RowIsFree(bool[,] cells, bool[,] taken, int firstColumn, int lastColumn, int row)
    {
        for (int column = firstColumn; column <= lastColumn; column++)
        {
            if (!cells[column, row] || taken[column, row])
                return false;
        }

        return true;
    }

    private static IReadOnlyList<LegendEntry> Legend(HashSet<char> used, IReadOnlyList<EnemyZoneMapArea> areas, EnemyZone zone, int? laraZone)
    {
        var legend = new List<LegendEntry>();

        if (used.Contains(Wall))
            legend.Add(new LegendEntry(Wall.ToString(), "a wall, where no enemy stands"));

        if (used.Contains(WallPortal))
            legend.Add(new LegendEntry(WallPortal.ToString(), "a wall portal: its sectors belong to the boxes of the room beyond"));

        if (used.Contains(NoBox))
            legend.Add(new LegendEntry(NoBox.ToString(), "a floor in no box, where no enemy stands: a sector on the border of the room, a floor not walkable for enemies, a room without pathfinding, or a dry floor too steep for the engine"));

        string kind = zone.ToString().ToLowerInvariant();

        foreach (EnemyZoneMapArea area in areas.Where(static area => area.Symbol != More))
        {
            string lara = area.Lara ? ", Lara's zone" : string.Empty;
            legend.Add(new LegendEntry(area.Symbol.ToString(), $"zone {area.Zone} of the {kind} enemies{lara}"));
        }

        if (used.Contains(More))
        {
            string lara = laraZone is int number && areas.Any(area => area.Symbol == More && area.Zone == number) ? "; Lara's zone is one of them" : string.Empty;
            legend.Add(new LegendEntry(More.ToString(), $"one of the zones after the {Symbols.Length} letters; the list of zones gives the sectors of each{lara}"));
        }

        return legend;
    }

    private static string DescribeCut(Room room, RectangleInt2 asked, RectangleInt2 area)
    {
        return $"The asked area x {asked.X0}-{asked.X1}, z {asked.Y0}-{asked.Y1} of the room ({room.NumXSectors} x {room.NumZSectors} sectors) is larger than "
            + $"{RoomTextMap.MaxSide} x {RoomTextMap.MaxSide} sectors, so the map shows x {area.X0}-{area.X1}, z {area.Y0}-{area.Y1}. Ask for another area to see the rest.";
    }
}
