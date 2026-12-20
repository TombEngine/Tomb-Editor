#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Wad;

namespace TombLib.LevelData.Analysis.TextViews;

/// <summary>
/// Draws a room seen from above as grids of text, one cell per sector: the plan (walls, diagonal walls, floor and portals), the heights and shapes of the
/// floor and the ceiling in clicks, the objects, and the triggers and flags of the sectors. Each grid comes with a legend of the symbols it uses.
/// </summary>
/// <remarks>
/// Rows run from the highest z (north) at the top to the lowest z at the bottom, and columns from the lowest x (west) on the left to the highest x on
/// the right, as in the 2D map of the editor. A map shows at most <see cref="MaxSide"/> sectors on each side; a larger area is cut, and the view says so.
/// The map reads the sectors as the level stores them; extra floor and ceiling splits and ghost blocks are left out.
/// </remarks>
public static class RoomTextMap
{
    /// <summary>The most sectors that a map shows on each side.</summary>
    public const int MaxSide = 32;

    /// <summary>How to read the grids of a map.</summary>
    public const string Reading =
        "Seen from above, one cell per sector: north (+z) is up and east (+x) is right. The first row of a grid names the columns (x); every other row "
        + "starts with its z. Heights are in clicks of 256 units, relative to the y of the room.";

    private const char Wall = '#';
    private const char Empty = '.';
    private const char Several = '+';

    private static readonly (char Symbol, string Meaning)[] s_flagMarks =
    [
        ('T', "a trigger covers the sector"),
        ('D', "a death floor (fire, lava or electricity)"),
        ('M', "the ceiling is a monkey swing"),
        ('C', "a climbable wall on at least one side of the sector"),
        ('B', "the box flag, which enemy pathfinding reads, is on"),
        ('N', "the floor is not walkable for enemies")
    ];

    /// <summary>Draws the map of a room.</summary>
    /// <param name="room">The room.</param>
    /// <param name="window">The sectors to show, in the coordinates of the room, or <see langword="null"/> for the whole room. An area larger than <see cref="MaxSide"/> on a side is cut.</param>
    /// <param name="layers">The grids to draw, or <see langword="null"/> for all of them.</param>
    /// <param name="objectKinds">The kinds of objects that the objects grid shows, or <see langword="null"/> for every kind.</param>
    /// <returns>The map.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The window is empty or not inside the room.</exception>
    public static RoomMapView Render(Room room, RectangleInt2? window = null, IReadOnlyCollection<RoomMapLayer>? layers = null, IReadOnlyCollection<MapObjectKind>? objectKinds = null)
    {
        RectangleInt2 asked = window ?? room.LocalArea;

        if (asked.X0 > asked.X1 || asked.Y0 > asked.Y1 || !room.LocalArea.Contains(asked))
            throw new ArgumentOutOfRangeException(nameof(window), asked, $"The area must be a non-empty part of the room {room.Name}, which has the sectors {room.LocalArea}.");

        var area = new RectangleInt2(asked.X0, asked.Y0, Math.Min(asked.X1, asked.X0 + MaxSide - 1), Math.Min(asked.Y1, asked.Y0 + MaxSide - 1));
        var letters = new PortalLetters(room);
        IReadOnlyList<MapPortal> portals = letters.Describe(area);
        IReadOnlyList<MapObjectMark> objects = MarkObjects(room, area, objectKinds);
        var grid = new MapGrid(room, area, letters, portals);
        var drawn = new List<TextLayer>();

        foreach (RoomMapLayer layer in Enum.GetValues<RoomMapLayer>())
        {
            if (layers is not null && !layers.Contains(layer))
                continue;

            drawn.Add(layer switch
            {
                RoomMapLayer.Plan => grid.Plan(),
                RoomMapLayer.Floor => grid.Heights(floor: true),
                RoomMapLayer.Ceiling => grid.Heights(floor: false),
                RoomMapLayer.Objects => grid.Objects(objects),
                _ => grid.Flags()
            });
        }

        return new RoomMapView(area, area == asked ? null : DescribeCut(room, asked, area), drawn, portals, objects);
    }

    /// <summary>Gets the symbol of a kind of object in the objects grid.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The symbol.</returns>
    public static char SymbolOf(MapObjectKind kind)
    {
        return kind switch
        {
            MapObjectKind.Lara => 'L',
            MapObjectKind.Moveable => 'M',
            MapObjectKind.Static => 'S',
            MapObjectKind.Light => '*',
            MapObjectKind.Camera => 'C',
            MapObjectKind.FlybyCamera => 'F',
            MapObjectKind.Sink => 'K',
            MapObjectKind.SoundSource => 'O',
            MapObjectKind.Sprite => 'P',
            MapObjectKind.Volume => 'V',
            MapObjectKind.ImportedGeometry => 'G',
            _ => 'N'
        };
    }

    /// <summary>Gets the kind of an object as the objects grid shows it.</summary>
    /// <param name="instance">The object.</param>
    /// <returns>The kind, or <see langword="null"/> for an object that the map does not show (an object group).</returns>
    public static MapObjectKind? KindOf(PositionBasedObjectInstance instance)
    {
        return instance switch
        {
            MoveableInstance moveable => moveable.WadObjectId == WadMoveableId.Lara ? MapObjectKind.Lara : MapObjectKind.Moveable,
            StaticInstance => MapObjectKind.Static,
            LightInstance => MapObjectKind.Light,
            FlybyCameraInstance => MapObjectKind.FlybyCamera,
            CameraInstance => MapObjectKind.Camera,
            SinkInstance => MapObjectKind.Sink,
            SoundSourceInstance => MapObjectKind.SoundSource,
            SpriteInstance => MapObjectKind.Sprite,
            VolumeInstance => MapObjectKind.Volume,
            ImportedGeometryInstance => MapObjectKind.ImportedGeometry,
            MemoInstance => MapObjectKind.Memo,
            _ => null
        };
    }

    private static string DescribeCut(Room room, RectangleInt2 asked, RectangleInt2 area)
    {
        return $"The asked area x {asked.X0}-{asked.X1}, z {asked.Y0}-{asked.Y1} of the room ({room.NumXSectors} x {room.NumZSectors} sectors) is larger than "
            + $"{MaxSide} x {MaxSide} sectors, so the map shows x {area.X0}-{area.X1}, z {area.Y0}-{area.Y1}. Ask for another area to see the rest.";
    }

    private static List<MapObjectMark> MarkObjects(Room room, RectangleInt2 area, IReadOnlyCollection<MapObjectKind>? kinds)
    {
        var marks = new List<MapObjectMark>();

        foreach (PositionBasedObjectInstance instance in room.Objects)
        {
            if (KindOf(instance) is not { } kind || (kinds is not null && !kinds.Contains(kind)))
                continue;

            int x = Math.Clamp((int)Math.Floor(instance.Position.X / Level.SectorSizeUnit), 0, room.NumXSectors - 1);
            int z = Math.Clamp((int)Math.Floor(instance.Position.Z / Level.SectorSizeUnit), 0, room.NumZSectors - 1);

            if (area.Contains(new VectorInt2(x, z)))
                marks.Add(new MapObjectMark(instance, kind, SymbolOf(kind), x, z));
        }

        return marks;
    }

    // The grids of one map: the columns and rows of its area, and the letters of its portals.
    private sealed class MapGrid
    {
        private readonly Room _room;
        private readonly PortalLetters _letters;
        private readonly IReadOnlyList<MapPortal> _portals;
        private readonly int[] _columns;
        private readonly int[] _rows;

        public MapGrid(Room room, RectangleInt2 area, PortalLetters letters, IReadOnlyList<MapPortal> portals)
        {
            _room = room;
            _letters = letters;
            _portals = portals;
            _columns = [.. Enumerable.Range(area.X0, area.X1 - area.X0 + 1)];
            _rows = [.. Enumerable.Range(area.Y0, area.Y1 - area.Y0 + 1).Reverse()];
        }

        public TextLayer Plan()
        {
            var used = new HashSet<string>(StringComparer.Ordinal);
            IReadOnlyList<string> rows = Draw(used, (sector, x, z) =>
            {
                if (sector.WallPortal is { } wallPortal)
                    return _letters.Of(wallPortal).ToString();

                if (sector.IsFullWall)
                    return Wall.ToString();

                if (sector.Type == SectorType.Wall)
                    return DiagonalWallSymbol(sector.Floor.DiagonalSplit).ToString();

                return FloorOpening(sector, x, z) is { } floorPortal ? _letters.Of(floorPortal).ToString() : Empty.ToString();
            });

            List<LegendEntry> legend = Legend(used,
            [
                (".", "floor"),
                ("#", "wall"),
                ("F", "diagonal wall in the north-west half (the corner of the lowest x and the highest z); the other half is floor"),
                ("7", "diagonal wall in the north-east half (the corner of the highest x and the highest z); the other half is floor"),
                ("L", "diagonal wall in the south-west half (the corner of the lowest x and the lowest z); the other half is floor"),
                ("J", "diagonal wall in the south-east half (the corner of the highest x and the lowest z); the other half is floor")
            ]);

            return new TextLayer("plan", rows, [.. legend, .. PortalLetters.Legend(_portals, used)]);
        }

        public TextLayer Heights(bool floor)
        {
            string surface = floor ? "floor" : "ceiling";
            var used = new HashSet<string>(StringComparer.Ordinal);
            IReadOnlyList<string> rows = Draw(used, (sector, x, z) =>
            {
                if (sector.WallPortal is { } wallPortal)
                    return _letters.Of(wallPortal).ToString();

                if (sector.IsFullWall)
                    return Wall.ToString();

                if ((floor ? FloorOpening(sector, x, z) : CeilingOpening(sector, x, z)) is { } portal)
                    return _letters.Of(portal).ToString();

                SectorSurface shape = floor ? sector.Floor : sector.Ceiling;

                return sector.Type == SectorType.Wall ? ClickText.Format(SurfaceShape.FlatPartHeight(shape)) : SurfaceShape.Cell(shape);
            }, HeightPattern);

            List<LegendEntry> legend = Legend(used,
            [
                ("#", "wall"),
                ("h", $"a flat {surface} at h clicks; on a diagonal wall, the {surface} of the half that is not wall"),
                ("a>b", $"a {surface} that rises from a to b clicks toward the east (+x)"),
                ("a<b", $"a {surface} that rises from a to b clicks toward the west (-x)"),
                ("a^b", $"a {surface} that rises from a to b clicks toward the north (+z)"),
                ("avb", $"a {surface} that rises from a to b clicks toward the south (-z)"),
                ("a~b", $"an uneven {surface} between a and b clicks: a diagonal step, a raised or lowered corner, or a slope on both axes")
            ]);

            return new TextLayer(surface, rows, [.. legend, .. PortalLetters.Legend(_portals, used)]);
        }

        public TextLayer Objects(IReadOnlyList<MapObjectMark> marks)
        {
            var bySector = marks.GroupBy(static mark => (mark.X, mark.Z)).ToDictionary(static group => group.Key, static group => group.ToList());
            var used = new HashSet<string>(StringComparer.Ordinal);
            IReadOnlyList<string> rows = Draw(used, (sector, x, z) =>
            {
                if (!bySector.TryGetValue((x, z), out List<MapObjectMark>? here))
                    return (sector.IsFullWall ? Wall : Empty).ToString();

                if (here.Count == 1)
                    return here[0].Symbol.ToString();

                return here.Count <= 9 ? here.Count.ToString(CultureInfo.InvariantCulture) : Several.ToString();
            }, static cell => cell.Length == 1 && cell[0] is >= '2' and <= '9' ? "n" : cell);

            var known = new List<(string Symbol, string Meaning)> { (".", "no object"), ("#", "wall, no object") };

            known.AddRange(Enum.GetValues<MapObjectKind>().Select(static kind => (SymbolOf(kind).ToString(), ObjectMeaning(kind))));
            known.Add(("n", "n objects (2 to 9) in the sector; the object list gives each"));
            known.Add(("+", "more than 9 objects in the sector"));

            return new TextLayer("objects", rows, Legend(used, known));
        }

        public TextLayer Flags()
        {
            var used = new HashSet<string>(StringComparer.Ordinal);
            IReadOnlyList<string> rows = Draw(used, (sector, _, _) =>
            {
                char[] marks = [.. s_flagMarks.Select(static mark => mark.Symbol).Where(symbol => HasMark(sector, symbol))];

                return marks.Length switch
                {
                    0 => (sector.IsFullWall ? Wall : Empty).ToString(),
                    1 => marks[0].ToString(),
                    _ => Several.ToString()
                };
            });

            var known = new List<(string Symbol, string Meaning)> { (".", "nothing"), ("#", "wall") };

            known.AddRange(s_flagMarks.Select(static mark => (mark.Symbol.ToString(), mark.Meaning)));
            known.Add(("+", "more than one of these marks; read the sector for which"));

            return new TextLayer("flags", rows, Legend(used, known));
        }

        private IReadOnlyList<string> Draw(HashSet<string> used, Func<Sector, int, int, string> cell, Func<string, string>? pattern = null)
        {
            return TextGrid.Render("z\\x", _columns, _rows, (row, column) =>
            {
                int x = _columns[column];
                int z = _rows[row];
                string text = cell(_room.Sectors[x, z], x, z);

                used.Add(pattern is null ? text : pattern(text));
                return text;
            });
        }

        private PortalInstance? FloorOpening(Sector sector, int x, int z)
        {
            if (sector.FloorPortal is not { } portal)
                return null;

            return _room.GetFloorRoomConnectionInfo(new VectorInt2(x, z)).AnyType == Room.RoomConnectionType.NoPortal ? null : portal;
        }

        private PortalInstance? CeilingOpening(Sector sector, int x, int z)
        {
            if (sector.CeilingPortal is not { } portal)
                return null;

            return _room.GetCeilingRoomConnectionInfo(new VectorInt2(x, z)).AnyType == Room.RoomConnectionType.NoPortal ? null : portal;
        }

        private static string HeightPattern(string cell)
        {
            for (int index = 1; index < cell.Length; index++)
            {
                if (cell[index] is '>' or '<' or '^' or 'v' or '~')
                    return "a" + cell[index] + "b";
            }

            return cell == Wall.ToString() || char.IsLetter(cell[0]) ? cell : "h";
        }

        private static List<LegendEntry> Legend(HashSet<string> used, IEnumerable<(string Symbol, string Meaning)> known)
            => [.. known.Where(entry => used.Contains(entry.Symbol)).Select(static entry => new LegendEntry(entry.Symbol, entry.Meaning))];

        private static char DiagonalWallSymbol(DiagonalSplit split)
        {
            return split switch
            {
                DiagonalSplit.XnZp => 'F',
                DiagonalSplit.XpZp => '7',
                DiagonalSplit.XnZn => 'L',
                _ => 'J'
            };
        }

        private static bool HasMark(Sector sector, char symbol)
        {
            return symbol switch
            {
                'T' => sector.Triggers.Count > 0,
                'D' => sector.HasFlag(SectorFlags.DeathFire) || sector.HasFlag(SectorFlags.DeathLava) || sector.HasFlag(SectorFlags.DeathElectricity),
                'M' => sector.HasFlag(SectorFlags.Monkey),
                'C' => (sector.Flags & SectorFlags.ClimbAny) != SectorFlags.None,
                'B' => sector.HasFlag(SectorFlags.Box),
                _ => sector.HasFlag(SectorFlags.NotWalkableFloor)
            };
        }

        private static string ObjectMeaning(MapObjectKind kind)
        {
            return kind switch
            {
                MapObjectKind.Lara => "Lara",
                MapObjectKind.Moveable => "a moveable (an enemy, a pickup, a door, a switch, a trap and so on)",
                MapObjectKind.Static => "a static mesh",
                MapObjectKind.Light => "a light",
                MapObjectKind.Camera => "a camera",
                MapObjectKind.FlybyCamera => "a flyby camera",
                MapObjectKind.Sink => "a sink",
                MapObjectKind.SoundSource => "a sound source",
                MapObjectKind.Sprite => "a sprite",
                MapObjectKind.Volume => "a volume",
                MapObjectKind.ImportedGeometry => "an imported geometry",
                _ => "a memo"
            };
        }
    }
}
