#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Analysis.TextViews;

/// <summary>
/// Draws a side section of a room as a grid of text: a vertical cut through one row or one column of sectors, with one column of text per sector and one
/// row per click (or per several clicks for a tall room), so the floor, the ceiling, the steps, the slopes and the openings read as a profile.
/// </summary>
/// <remarks>
/// The cut runs through the middle of its sectors. Each surface is read where the cut crosses it, the way the room geometry builds it, so a slope
/// shows as <c>/</c> or <c>\</c> in the rows it crosses and a diagonal step as the profile of its two triangles. The section shows at most
/// <see cref="MaxLength"/> sectors along the cut and at most <see cref="MaxRows"/> rows; a longer cut is cut, and a taller room gets more clicks per
/// row, and the view says so. Extra floor and ceiling splits and ghost blocks are left out.
/// </remarks>
public static class RoomTextSection
{
    /// <summary>The most sectors that a section shows along its cut.</summary>
    public const int MaxLength = 64;

    /// <summary>The most rows that a section has.</summary>
    public const int MaxRows = 64;

    private const char Solid = '#';
    private const char Air = '.';
    private const char Liquid = '~';
    private const char HalfWall = '%';

    private static readonly float[] s_samples = [0.0f, 0.25f, 0.5f, 0.75f, 1.0f];

    /// <summary>Draws a side section of a room.</summary>
    /// <param name="room">The room.</param>
    /// <param name="axis">The axis along which the cut runs.</param>
    /// <param name="at">The row (the z, for a cut along X) or the column (the x, for a cut along Z) that the cut runs through.</param>
    /// <param name="from">The first sector along the cut to show, or <see langword="null"/> for the first sector of the room.</param>
    /// <param name="to">The last sector along the cut to show, or <see langword="null"/> for the last sector of the room.</param>
    /// <returns>The section.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The cut or its range is not inside the room.</exception>
    public static RoomSectionView Render(Room room, SectionAxis axis, int at, int? from = null, int? to = null)
    {
        int across = axis == SectionAxis.X ? room.NumZSectors : room.NumXSectors;
        int along = axis == SectionAxis.X ? room.NumXSectors : room.NumZSectors;

        if (at < 0 || at >= across)
            throw new ArgumentOutOfRangeException(nameof(at), at, $"The cut must run through the room {room.Name}, which has the {(axis == SectionAxis.X ? "rows z" : "columns x")} 0 to {across - 1}.");

        int first = from ?? 0;
        int asked = to ?? along - 1;

        if (first < 0 || asked >= along || first > asked)
            throw new ArgumentOutOfRangeException(nameof(from), $"The range {first} to {asked} must be a non-empty part of 0 to {along - 1}, the sectors of the room {room.Name} along {axis}.");

        int last = Math.Min(asked, first + MaxLength - 1);
        var letters = new PortalLetters(room);
        Column[] columns = [.. Enumerable.Range(first, last - first + 1).Select(index => Profile(room, letters, axis, at, index))];
        (int bottom, int rows, int step) = Range(columns);
        bool liquid = room.Properties.Type is RoomType.Water or RoomType.Quicksand;
        var used = new HashSet<string>(StringComparer.Ordinal);
        int[] labels = [.. Enumerable.Range(0, rows).Select(row => (bottom / Level.FullClickHeight) + ((rows - 1 - row) * step))];

        IReadOnlyList<string> grid = TextGrid.Render(axis == SectionAxis.X ? "y\\x" : "y\\z", [.. Enumerable.Range(first, last - first + 1)], labels, (row, column) =>
        {
            int bandBottom = labels[row] * Level.FullClickHeight;
            string cell = Cell(columns[column], bandBottom, bandBottom + (step * Level.FullClickHeight), liquid).ToString();

            used.Add(cell);
            return cell;
        });

        RectangleInt2 cutArea = axis == SectionAxis.X ? new RectangleInt2(first, at, last, at) : new RectangleInt2(at, first, at, last);
        IReadOnlyList<MapPortal> portals = letters.Describe(cutArea);
        var legend = new List<LegendEntry>(Legend(used));

        legend.AddRange(PortalLetters.Legend(portals, used));

        string? cut = last == asked
            ? null
            : $"The asked range {first} to {asked} is longer than {MaxLength} sectors, so the section shows {first} to {last}. Ask for another range to see the rest.";

        int top = (bottom / Level.FullClickHeight) + (rows * step);

        List<string> notes = [.. Enumerable.Range(first, last - first + 1).SelectMany(index => StepHalfNotes(room, axis, at, index))];
        var section = new TextLayer("section", grid, legend, notes.Count == 0 ? null : notes);

        return new RoomSectionView(first, last, cut, Reading(axis, at, step), bottom / Level.FullClickHeight, top, step, section, portals);
    }

    // The notes of a sector of the cut whose floor or ceiling has a detached step half, whose own heights the profile shows only where the cut crosses it.
    // A wall portal shows the room behind it, which the notes leave out.
    private static IEnumerable<string> StepHalfNotes(Room room, SectionAxis axis, int at, int index)
    {
        int x = axis == SectionAxis.X ? index : at;
        int z = axis == SectionAxis.X ? at : index;
        Sector sector = room.Sectors[x, z];

        if (sector.WallPortal is not null || sector.IsFullWall)
            yield break;

        if (StepHalfHeights.Of(sector.Floor) is { } floor)
            yield return $"x {x}, z {z}: floor {ClickText.StepHalf(floor)}";

        if (StepHalfHeights.Of(sector.Ceiling) is { } ceiling)
            yield return $"x {x}, z {z}: ceiling {ClickText.StepHalf(ceiling)}";
    }

    private static string Reading(SectionAxis axis, int at, int step)
    {
        string where = axis == SectionAxis.X
            ? $"A vertical cut along x through the row z = {at}, seen from the south: west (-x) is left and east (+x) is right"
            : $"A vertical cut along z through the column x = {at}, seen from the east: south (-z) is left and north (+z) is right";

        string rows = step == 1 ? "one row per click (256 units)" : $"one row per {step} clicks ({step * Level.FullClickHeight} units), because the room is taller than {MaxRows} clicks";

        return $"{where}; one column per sector and {rows}. The label of a row is the height of its bottom in clicks, relative to the y of the room; the first row names the sectors along the cut.";
    }

    // The range of heights to draw: from one click below the lowest floor to one click above the highest ceiling of the open sectors.
    private static (int Bottom, int Rows, int Step) Range(Column[] columns)
    {
        Column[] open = [.. columns.Where(static column => !column.Solid)];

        if (open.Length == 0)
            open = columns;

        float lowest = open.Min(static column => column.Floor.Low);
        float highest = open.Max(static column => column.Ceiling.High);

        if (highest < lowest)
            highest = lowest;

        int bottom = ((int)Math.Floor(lowest / Level.FullClickHeight) - 1) * Level.FullClickHeight;
        int top = ((int)Math.Ceiling(highest / Level.FullClickHeight) + 1) * Level.FullClickHeight;
        int clicks = (top - bottom) / Level.FullClickHeight;
        int step = Math.Max(1, (clicks + MaxRows - 1) / MaxRows);

        return (bottom, (clicks + step - 1) / step, step);
    }

    private static char Cell(Column column, int bandBottom, int bandTop, bool liquid)
    {
        if (column.Solid)
            return Solid;

        if (bandTop <= column.Floor.Low)
            return column.Below ?? Solid;

        if (bandBottom >= column.Ceiling.High)
            return column.Above ?? Solid;

        if (bandBottom < column.Floor.High)
            return Slope(column.Floor.Rise, '_');

        if (bandTop > column.Ceiling.Low)
            return Slope(column.Ceiling.Rise, '-');

        return column.Open ?? (liquid ? Liquid : Air);
    }

    private static char Slope(float rise, char flat)
        => rise > 0.0f ? '/' : rise < 0.0f ? '\\' : flat;

    private static IEnumerable<LegendEntry> Legend(HashSet<string> used)
    {
        (string Symbol, string Meaning)[] known =
        [
            (".", "open space"),
            ("~", "open space under water or quicksand (the room is a water or quicksand room)"),
            ("#", "solid: a wall, or the ground below a floor or above a ceiling"),
            ("%", "a diagonal wall, which fills half of the sector"),
            ("/", "a floor or ceiling that rises to the right inside the row"),
            ("\\", "a floor or ceiling that falls to the right inside the row"),
            ("_", "a flat floor inside the row (its height is not on the edge of a row)"),
            ("-", "a flat ceiling inside the row (its height is not on the edge of a row)")
        ];

        return known.Where(entry => used.Contains(entry.Symbol)).Select(static entry => new LegendEntry(entry.Symbol, entry.Meaning));
    }

    // Reads one sector of the cut: its floor and ceiling where the cut crosses them, and what fills its open rows and the rows below and above it.
    private static Column Profile(Room room, PortalLetters letters, SectionAxis axis, int at, int index)
    {
        int x = axis == SectionAxis.X ? index : at;
        int z = axis == SectionAxis.X ? at : index;
        Sector sector = room.Sectors[x, z];

        if (sector.WallPortal is { } wallPortal)
            return Opening(room, axis, x, z, letters.Of(wallPortal));

        if (sector.IsFullWall)
            return new Column(true, Surface.Flat(sector.Floor.Min), Surface.Flat(sector.Ceiling.Max), null, null, null);

        if (sector.Type == SectorType.Wall)
            return new Column(false, Surface.StepHalf(sector.Floor), Surface.StepHalf(sector.Ceiling), HalfWall, null, null);

        var position = new VectorInt2(x, z);
        char? below = sector.FloorPortal is { } floorPortal && room.GetFloorRoomConnectionInfo(position).AnyType != Room.RoomConnectionType.NoPortal ? letters.Of(floorPortal) : null;
        char? above = sector.CeilingPortal is { } ceilingPortal && room.GetCeilingRoomConnectionInfo(position).AnyType != Room.RoomConnectionType.NoPortal ? letters.Of(ceilingPortal) : null;

        return new Column(false, Surface.Read(sector.Floor, axis), Surface.Read(sector.Ceiling, axis), null, below, above);
    }

    // A wall portal: its sector holds the space of the room behind it, whose floor and ceiling bound the opening; its open rows hold the letter of the portal.
    private static Column Opening(Room room, SectionAxis axis, int x, int z, char letter)
    {
        RoomSectorPair behind = room.GetSectorTryThroughPortal(x, z);

        if (behind.Sector is not { } sector || sector.IsAnyWall)
            return new Column(true, Surface.Flat(0), Surface.Flat(0), null, null, null);

        int offset = behind.Room.Position.Y - room.Position.Y;

        return new Column(false, Surface.Read(sector.Floor, axis, offset), Surface.Read(sector.Ceiling, axis, offset), letter, null, null);
    }

    // One sector of the cut. Solid fills every row; Open, Below and Above replace the open space, the ground below the floor and the ground above the ceiling.
    private readonly record struct Column(bool Solid, Surface Floor, Surface Ceiling, char? Open, char? Below, char? Above);

    // A floor or a ceiling where the cut crosses it: its lowest and highest point in world units, and how much it rises from the left end to the right end.
    private readonly record struct Surface(float Low, float High, float Rise)
    {
        public static Surface Flat(int height)
            => new(height, height, 0.0f);

        // The floor or the ceiling beside a diagonal wall: its step half, flat at the apex unless it is detached, when it spans its own corners.
        public static Surface StepHalf(SectorSurface surface)
        {
            (int lowest, int highest) = SurfaceShape.Of(surface).StepHalfRange;
            return new(lowest, highest, 0.0f);
        }

        // The cut through the middle of a diagonal step crosses its diagonal, where the main half is read.
        public static Surface Read(SectorSurface surface, SectionAxis axis, int offset = 0)
        {
            SurfaceShape shape = SurfaceShape.Of(surface);
            float[] heights = [.. s_samples.Select(sample => offset + (axis == SectionAxis.X ? shape.HeightAt(sample, 0.5f, diagonalOnMainHalf: true) : shape.HeightAt(0.5f, sample, diagonalOnMainHalf: true)))];

            return new Surface(heights.Min(), heights.Max(), heights[^1] - heights[0]);
        }
    }
}
