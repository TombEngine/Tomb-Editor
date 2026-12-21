#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TombLib.LevelData.Analysis.TextViews;

namespace TombLib.LevelData.Analysis.Lighting;

/// <summary>
/// Draws the estimated light of a room (<see cref="RoomLightEstimate"/>) seen from above as two grids of text, one cell per sector, laid out like the
/// text map of a room: the brightness of each floor and the depth of each sector, both in percent of normal brightness.
/// </summary>
public static class RoomLightMap
{
    /// <summary>The most sectors that the grids show on each side, as many as the text map of a room shows.</summary>
    public const int MaxSide = RoomTextMap.MaxSide;

    /// <summary>How to read the grids.</summary>
    public const string Reading =
        "Seen from above, one cell per sector: north (+z) is up and east (+x) is right. The first row of a grid names the columns (x); every other row "
        + "starts with its z. Values are in percent of normal brightness: 100 shows a texture as it is painted, 0 is black and 200 is the most the engines show.";

    private const string Wall = "#";
    private const string NoFloor = "-";

    /// <summary>Draws the grids of an area of a room.</summary>
    /// <param name="estimate">The estimate of the room.</param>
    /// <param name="window">The sectors to show, in the coordinates of the room, or <see langword="null"/> for the whole room. An area larger than <see cref="MaxSide"/> on a side is cut.</param>
    /// <returns>The grids.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The window is empty or not inside the room.</exception>
    public static RoomLightMapView Render(RoomLightEstimate estimate, RectangleInt2? window = null)
    {
        Room room = estimate.Room;
        RectangleInt2 asked = window ?? room.LocalArea;

        if (asked.X0 > asked.X1 || asked.Y0 > asked.Y1 || !room.LocalArea.Contains(asked))
            throw new ArgumentOutOfRangeException(nameof(window), asked, $"The area must be a non-empty part of the room {room.Name}, which has the sectors {room.LocalArea}.");

        var area = new RectangleInt2(asked.X0, asked.Y0, Math.Min(asked.X1, asked.X0 + MaxSide - 1), Math.Min(asked.Y1, asked.Y0 + MaxSide - 1));
        int[] columns = [.. Enumerable.Range(area.X0, area.X1 - area.X0 + 1)];
        int[] rows = [.. Enumerable.Range(area.Y0, area.Y1 - area.Y0 + 1).Reverse()];

        var lightSymbols = new HashSet<string>(StringComparer.Ordinal);
        IReadOnlyList<string> lightRows = TextGrid.Render("z\\x", columns, rows, (row, column) =>
        {
            SectorLight? sector = estimate.At(columns[column], rows[row]);
            string cell = sector is null ? Wall : sector.Brightness is { } brightness ? Percent(brightness) : NoFloor;

            lightSymbols.Add(sector?.Brightness is null ? cell : "n");
            return cell;
        });

        var depthSymbols = new HashSet<string>(StringComparer.Ordinal);
        IReadOnlyList<string> depthRows = TextGrid.Render("z\\x", columns, rows, (row, column) =>
        {
            SectorLight? sector = estimate.At(columns[column], rows[row]);

            depthSymbols.Add(sector is null ? Wall : "n");
            return sector is null ? Wall : Percent(sector.Depth);
        });

        var light = new TextLayer("light", lightRows, Legend(lightSymbols,
        [
            ("n", $"the mean brightness of the floor of the sector, in percent; below {Threshold(LightingThresholds.TooDark)} reads as black in the game"),
            (NoFloor, "no floor face: an opening in the floor or a wall portal"),
            (Wall, "wall")
        ]));

        var depth = new TextLayer("depth", depthRows, Legend(depthSymbols,
        [
            ("n", $"how much brighter the brightest face that faces one of the six axis directions is than the darkest one, at the middle of the sector, in percent; "
                + $"below {Threshold(LightingThresholds.Flat)} faces look the same whatever way they face (only sun and spot lights give depth)"),
            (Wall, "wall")
        ]));

        return new RoomLightMapView(area, area == asked ? null : DescribeCut(room, asked, area), light, depth);
    }

    private static string DescribeCut(Room room, RectangleInt2 asked, RectangleInt2 area)
    {
        return $"The asked area x {asked.X0}-{asked.X1}, z {asked.Y0}-{asked.Y1} of the room ({room.NumXSectors} x {room.NumZSectors} sectors) is larger than "
            + $"{MaxSide} x {MaxSide} sectors, so the grids show x {area.X0}-{area.X1}, z {area.Y0}-{area.Y1}. Ask for another area to see the rest.";
    }

    private static string Percent(float brightness)
        => ((int)MathF.Round(brightness * 100.0f)).ToString(CultureInfo.InvariantCulture);

    private static string Threshold(float brightness)
        => (brightness * 100.0f).ToString("0.#", CultureInfo.InvariantCulture);

    private static LegendEntry[] Legend(HashSet<string> used, (string Symbol, string Meaning)[] entries)
        => [.. entries.Where(entry => used.Contains(entry.Symbol)).Select(static entry => new LegendEntry(entry.Symbol, entry.Meaning))];
}
