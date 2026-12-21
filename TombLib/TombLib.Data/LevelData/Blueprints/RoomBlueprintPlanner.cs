#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.TextViews;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Blueprints;

/// <summary>
/// Works out what a blueprint (<see cref="RoomBlueprint"/>) changes in a room, or how it builds a new one, and checks all of it before anything changes, so a
/// bad blueprint is refused whole with the line and the column of its first problem.
/// </summary>
/// <remarks>
/// <para>
/// <b>What changes.</b> A cell that is the same as the cell that the map of the room draws there (<see cref="RoomTextMap"/>) keeps the sector as it is, so an
/// uneven surface, a fraction of a click, a split direction or a portal that the text cannot spell survives a round trip untouched. Only a sector with a cell
/// that differs is changed. The plan grid gives the kind of a sector (floor, wall, diagonal wall); the floor and ceiling grids give the heights. A grid that the
/// blueprint leaves out keeps what it would draw: a sector that the plan turns into a wall keeps its heights, a diagonal wall turned into a floor keeps the
/// height of its free half, and a sector turned into a diagonal wall keeps the height of the corner that its free half is flat at.
/// </para>
/// <para>
/// <b>The size.</b> A blueprint inside the room reshapes those sectors. A blueprint that covers the whole room and reaches beyond it gives the room its own size
/// (the room grows; its new sectors start at the lowest floor and the highest ceiling of the room), and needs a plan grid. A blueprint for a new room starts at
/// x 0 and z 0 and needs a plan grid. A room never shrinks by a blueprint, and a room with a flip room keeps its size.
/// </para>
/// <para>
/// <b>Portals.</b> The portals of the room stay where they are: a blueprint keeps their letters where the map draws them and cannot remove, move or open one.
/// A letter that no portal of the room has marks a new portal on a rectangle of sectors: on the border of the room a portal in that wall, inside the room an
/// opening in the floor (the plan and floor grids) or in the ceiling (the ceiling grid). Which room it leads to is decided when it is added
/// (<see cref="RoomBlueprintBuilder.AddPortal"/>).
/// </para>
/// </remarks>
public static class RoomBlueprintPlanner
{
    /// <summary>Works out what a blueprint changes.</summary>
    /// <param name="blueprint">The blueprint.</param>
    /// <param name="room">The room to reshape, or <see langword="null"/> to build a new room.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="RoomBlueprintException">The blueprint cannot be built; the exception names the line and the column of the problem.</exception>
    public static RoomBlueprintPlan Plan(RoomBlueprint blueprint, Room? room)
        => new Planner(blueprint, room).Run();

    private enum Kind
    {
        Floor,
        Wall,
        DiagonalWall
    }

    private enum Opening
    {
        Wall,
        Floor,
        Ceiling
    }

    private readonly record struct Shape(Kind Kind, DiagonalSplit Split);

    // A sector of the blueprint: its cells, and the cells that the map of the room draws there now (null for a sector that the room does not have yet).
    private sealed record Place(int X, int Z, bool Border, Sector? Current, BlueprintCell? Plan, BlueprintCell? Floor, BlueprintCell? Ceiling, string? DrawnPlan, string? DrawnFloor, string? DrawnCeiling)
    {
        public string Name
            => $"x {X}, z {Z}";

        public bool Touched
            => Current is null || Changed(Plan, DrawnPlan) || Changed(Floor, DrawnFloor) || Changed(Ceiling, DrawnCeiling);

        public BlueprintCell FirstChanged
            => Cells().First(entry => Changed(entry.Cell, entry.Drawn)).Cell;

        public bool Changed(BlueprintCell? cell, string? drawn)
            => cell is { } value && (Current is null || value.Text != drawn);

        // The cells that the blueprint has for the sector, with the name of their grid and what the map draws there.
        public IEnumerable<(BlueprintCell Cell, string Grid, string? Drawn)> Cells()
        {
            if (Plan is { } plan)
                yield return (plan, "plan", DrawnPlan);

            if (Floor is { } floor)
                yield return (floor, "floor", DrawnFloor);

            if (Ceiling is { } ceiling)
                yield return (ceiling, "ceiling", DrawnCeiling);
        }
    }

    private sealed class Planner(RoomBlueprint blueprint, Room? room)
    {
        private readonly PortalLetters? _letters = room is null ? null : new PortalLetters(room);
        private readonly List<BlueprintSector> _sectors = [];
        private readonly Dictionary<char, Dictionary<VectorInt2, (Opening Side, BlueprintCell Cell)>> _openings = [];
        private RectangleInt2 _area;
        private bool _resizes;
        private int _defaultFloor;
        private int _defaultCeiling = Room.DefaultHeight;

        public RoomBlueprintPlan Run()
        {
            DecideArea();

            if (_resizes)
                KeepWallPortalsOnTheBorder();

            // Row by row from the top down, in the order that the rows are written.
            for (int z = blueprint.Area.Y1; z >= blueprint.Area.Y0; z--)
            {
                for (int x = blueprint.Area.X0; x <= blueprint.Area.X1; x++)
                    PlanSector(PlaceAt(x, z));
            }

            List<BlueprintPortal> portals = [.. _openings.Select(MakePortal).OrderBy(static portal => portal.Line).ThenBy(static portal => portal.Column)];

            return new RoomBlueprintPlan(_area, room is null, _resizes, _defaultFloor, _defaultCeiling, _sectors, portals);
        }

        private void DecideArea()
        {
            RectangleInt2 drawn = blueprint.Area;

            if (room is null)
            {
                if (drawn.X0 != 0 || drawn.Y0 != 0)
                {
                    throw new RoomBlueprintException(blueprint.Line, 1,
                        $"A new room is drawn from x 0 and z 0, its corner of the lowest x and the lowest z, but this blueprint covers {RoomBlueprintParser.Describe(drawn)}.");
                }

                _area = drawn;
            }
            else if (room.LocalArea.Contains(drawn))
            {
                _area = room.LocalArea;
            }
            else if (drawn.Contains(room.LocalArea))
            {
                if (room.Alternated)
                {
                    throw new RoomBlueprintException(blueprint.Line, 1,
                        $"The blueprint covers {RoomBlueprintParser.Describe(drawn)}, beyond room {room.Name} ({RoomBlueprintParser.Describe(room.LocalArea)}), so it would grow the room, "
                        + "but a room with a flip room keeps its size, which the flip room shares. Write a blueprint inside the room.");
                }

                _area = drawn;
                _resizes = true;
                _defaultFloor = room.GetLowestCorner();
                _defaultCeiling = room.GetHighestCorner();
            }
            else
            {
                throw new RoomBlueprintException(blueprint.Line, 1,
                    $"The blueprint covers {RoomBlueprintParser.Describe(drawn)}, and room {room.Name} has {RoomBlueprintParser.Describe(room.LocalArea)}. A blueprint either lies inside "
                    + "the room (it reshapes those sectors) or covers the whole room (it can also grow the room to its own size); to make a room smaller, crop it with rooms.crop.");
            }

            if (room is not null && !_resizes)
                return;

            if (blueprint.Plan is null)
            {
                throw new RoomBlueprintException(blueprint.Line, 1,
                    room is null
                        ? "A blueprint that builds a room needs a plan grid, which says what each sector is."
                        : "A blueprint that grows a room needs a plan grid, which says what each new sector is.");
            }

            if (_area.Width < 2 || _area.Height < 2)
            {
                throw new RoomBlueprintException(blueprint.Line, 1,
                    $"A room is at least 3 by 3 sectors, the border walls included; this one would be {_area.Width + 1} by {_area.Height + 1}.");
            }
        }

        // A room that grows keeps its portals in the walls only if they stay on its border.
        private void KeepWallPortalsOnTheBorder()
        {
            if (room is null || blueprint.Plan is not { } plan)
                return;

            foreach (PortalInstance portal in room.Portals)
            {
                RectangleInt2 area = portal.Area;

                bool onBorder = portal.Direction switch
                {
                    PortalDirection.Floor or PortalDirection.Ceiling => true,
                    PortalDirection.WallNegativeX => area.X0 == _area.X0,
                    PortalDirection.WallPositiveX => area.X1 == _area.X1,
                    PortalDirection.WallNegativeZ => area.Y0 == _area.Y0,
                    _ => area.Y1 == _area.Y1
                };

                if (onBorder)
                    continue;

                throw At(plan[area.X0, area.Y0],
                    $"Portal {LetterOf(portal)} in the {PortalLetters.DescribeSide(portal.Direction)} would end up inside the room, which grows to {RoomBlueprintParser.Describe(_area)}. "
                    + "Delete the portal with objects.delete first, or let the room grow on its other sides.");
            }
        }

        private Place PlaceAt(int x, int z)
        {
            bool border = x == _area.X0 || x == _area.X1 || z == _area.Y0 || z == _area.Y1;
            BlueprintCell? plan = blueprint.Plan?[x, z];
            BlueprintCell? floor = blueprint.Floor?[x, z];
            BlueprintCell? ceiling = blueprint.Ceiling?[x, z];

            if (room is null || _letters is null || !room.LocalArea.Contains(new VectorInt2(x, z)))
                return new Place(x, z, border, null, plan, floor, ceiling, null, null, null);

            return new Place(
                x,
                z,
                border,
                room.Sectors[x, z],
                plan,
                floor,
                ceiling,
                plan is null ? null : MapCells.Plan(room, _letters, x, z),
                floor is null ? null : MapCells.Height(room, _letters, x, z, floor: true),
                ceiling is null ? null : MapCells.Height(room, _letters, x, z, floor: false));
        }

        private void PlanSector(Place place)
        {
            if (!place.Touched)
                return;

            if (place.Current?.WallPortal is { } wallPortal)
            {
                throw At(place.FirstChanged,
                    $"The sector {place.Name} is part of portal {LetterOf(wallPortal)} in the {PortalLetters.DescribeSide(wallPortal.Direction)}. A blueprint keeps the portals of a room "
                    + "as rooms.map draws them: to remove this one, delete it with objects.delete, then write the blueprint again.");
            }

            if (place.Border)
                CheckBorder(place);
            else
                CheckOpeningsAgree(place);

            Shape? before = place.Current is { } current ? ShapeOf(current) : null;
            Shape shape = place.Plan is { } plan && place.Changed(plan, place.DrawnPlan)
                ? ShapeOfPlan(place, plan)
                : before ?? throw new InvalidOperationException("A sector that the room does not have yet is drawn by the plan grid, which the blueprint must have.");
            bool reshaped = shape != before;
            SectorSurface? floor = Surface(place, place.Floor, place.DrawnFloor, shape, reshaped, isFloor: true);
            SectorSurface? ceiling = Surface(place, place.Ceiling, place.DrawnCeiling, shape, reshaped, isFloor: false);

            CheckHeadroom(place, shape, floor, ceiling);

            SectorType? type = reshaped ? TypeOf(shape, place.Border) : null;

            if (type is not null || floor is not null || ceiling is not null)
                _sectors.Add(new BlueprintSector(place.X - _area.X0, place.Z - _area.Y0, type, floor, ceiling));
        }

        // The border of a room is wall: every cell there is # or the letter of a portal in the wall, the same letter in every grid.
        private static void CheckBorder(Place place)
        {
            (BlueprintCell Cell, string Grid, string? Drawn)[] cells = [.. place.Cells()];

            foreach ((BlueprintCell cell, _, _) in cells)
            {
                if (cell.Text != MapCells.Wall.ToString() && !IsLetter(cell.Text))
                    throw At(cell, $"The sector {place.Name} is on the border of the room, which is wall: write # there, or the letter of a portal in the wall.");
            }

            (BlueprintCell first, string firstGrid, _) = cells[0];

            foreach ((BlueprintCell cell, string grid, _) in cells.Skip(1))
            {
                if (cell.Text != first.Text)
                {
                    throw At(cell,
                        $"The sector {place.Name} on the border is {first.Text} in the {firstGrid} grid and {cell.Text} in the {grid} grid. A portal in a wall is drawn with its "
                        + "letter in every grid, and a plain border wall with #.");
                }
            }
        }

        // Inside the room, a floor that opens into a portal is drawn with the same letter in both the plan grid and the floor grid.
        private static void CheckOpeningsAgree(Place place)
        {
            if (place.Plan is not { } plan || place.Floor is not { } floor)
                return;

            if (IsLetter(plan.Text) && floor.Text != plan.Text)
                throw At(place.Changed(floor, place.DrawnFloor) ? floor : plan, $"The plan opens the floor of {place.Name} into portal {plan.Text}: write {plan.Text} in the floor grid too.");

            // A diagonal wall over a floor portal keeps the letter of the portal in the floor grid, as the map draws it.
            bool diagonalOverPortal = MapCells.DiagonalWalls.Contains(plan.Text[0]) && floor.Text == place.DrawnFloor;

            if (IsLetter(floor.Text) && plan.Text != floor.Text && !diagonalOverPortal)
            {
                throw At(place.Changed(floor, place.DrawnFloor) ? floor : plan,
                    $"The floor grid opens {place.Name} into portal {floor.Text}, but the plan draws {plan.Text} there. A floor that opens into a portal is drawn with its letter "
                    + "in the plan and in the floor grid; a sector without an opening has a height in the floor grid.");
            }
        }

        private Shape ShapeOfPlan(Place place, BlueprintCell plan)
        {
            char symbol = plan.Text[0];

            if (symbol == MapCells.Wall)
                return new Shape(Kind.Wall, DiagonalSplit.None);

            if (symbol == MapCells.Floor)
                return new Shape(Kind.Floor, DiagonalSplit.None);

            if (MapCells.DiagonalSplitOf(symbol) is var split && split != DiagonalSplit.None)
                return new Shape(Kind.DiagonalWall, split);

            CheckNewLetter(place, plan, "plan", null);
            Record(symbol, place, place.Border ? Opening.Wall : Opening.Floor, plan);

            return new Shape(place.Border ? Kind.Wall : Kind.Floor, DiagonalSplit.None);
        }

        private SectorSurface? Surface(Place place, BlueprintCell? cell, string? drawn, Shape shape, bool reshaped, bool isFloor)
        {
            string surface = isFloor ? "floor" : "ceiling";

            if (cell is not { } value)
                return reshaped ? Derive(place.Current, shape, isFloor) : null;

            if (!reshaped && value.Text == drawn)
                return null;

            string text = value.Text;

            if (text == MapCells.Wall.ToString())
            {
                if (shape.Kind == Kind.Wall)
                    return reshaped ? Derive(place.Current, shape, isFloor) : null;

                throw At(value, shape.Kind == Kind.Floor
                    ? $"The plan makes {place.Name} a floor: write the height of its {surface} here, not #."
                    : $"The plan makes {place.Name} a diagonal wall: write the height of the {surface} of its free half here, not #.");
            }

            if (IsLetter(text))
            {
                CheckNewLetter(place, value, surface, drawn);

                if (place.Border)
                {
                    Record(text[0], place, Opening.Wall, value);
                    return reshaped ? Derive(place.Current, shape, isFloor) : null;
                }

                if (shape.Kind != Kind.Floor)
                    throw At(value, $"A new portal opens the floor or the ceiling of a floor sector, and the plan makes {place.Name} {Describe(shape)}.");

                Record(text[0], place, isFloor ? Opening.Floor : Opening.Ceiling, value);

                // The builder sets the surface to meet the other room when it adds the portal.
                return reshaped ? Derive(place.Current, shape, isFloor) : null;
            }

            if (shape.Kind == Kind.Wall)
                throw At(value, $"The plan makes {place.Name} a wall: write # in the {surface} grid, not a height.");

            _ = BlueprintHeight.TryParse(text, out BlueprintHeight height);

            if (shape.Kind == Kind.DiagonalWall)
            {
                if (!height.IsFlat)
                    throw At(value, $"A diagonal wall leaves a flat {surface} beside it: write one height at {place.Name}, not {text}.");

                return BlueprintHeight.Flat(height.From, shape.Split);
            }

            return height.ToSurface() ?? throw At(value,
                $"{text} is an uneven {surface}. A blueprint keeps an uneven surface where rooms.map draws it, but cannot build one: write a flat height (h) or a plane "
                + $"(a>b, a<b, a^b or avb) at {place.Name}, and shape single corners with the geometry commands.");
        }

        // A letter in a changed cell must be a new one: ? and the letters of the portals of the room are kept only where the map draws them.
        private void CheckNewLetter(Place place, BlueprintCell cell, string grid, string? drawn)
        {
            char letter = cell.Text[0];

            if (cell.Text == drawn)
            {
                throw At(cell,
                    $"The {grid} grid keeps the opening of portal {letter} at {place.Name}, but the plan changes what the sector is. Write the {grid} of the sector as it now is: "
                    + "# for a wall, a height for a floor or a diagonal wall.");
            }

            if (letter == PortalLetters.Overflow)
            {
                throw At(cell,
                    $"? marks the portals of a room beyond its {PortalLetters.Letters.Length} letters, and a blueprint keeps it only where rooms.map draws it. Mark a new portal "
                    + "with a letter that no portal of the room has.");
            }

            if (_letters?.PortalOf(letter) is { } existing)
            {
                throw At(cell,
                    $"Portal {letter} of the room is not drawn at {place.Name} (it covers {RoomBlueprintParser.Describe(existing.Area)}). A blueprint keeps the portals of a room "
                    + "where rooms.map draws them: mark a new portal with a letter that no portal of the room has, and delete a portal with objects.delete.");
            }
        }

        private void Record(char letter, Place place, Opening side, BlueprintCell cell)
        {
            if (!_openings.TryGetValue(letter, out Dictionary<VectorInt2, (Opening Side, BlueprintCell Cell)>? cells))
                _openings[letter] = cells = [];

            if (cells.Count > 0 && cells.Values.First() is var other && other.Side != side)
            {
                throw At(cell,
                    $"The letter {letter} marks a new {Name(side)} portal at {place.Name} and a new {Name(other.Side)} portal on line {other.Cell.Line}: one letter is one new portal.");
            }

            PortalInstance? taken = side switch
            {
                Opening.Floor => place.Current?.FloorPortal,
                Opening.Ceiling => place.Current?.CeilingPortal,
                _ => null
            };

            if (taken is not null)
            {
                throw At(cell,
                    $"The sector {place.Name} already has portal {LetterOf(taken)} in its {Name(side)} (it does not open here, so rooms.map draws a height): a sector has one "
                    + $"{Name(side)} portal. Delete that portal with objects.delete first, or write the heights that make it open.");
            }

            cells.TryAdd(new VectorInt2(place.X, place.Z), (side, cell));
        }

        private SectorSurface Derive(Sector? current, Shape shape, bool isFloor)
        {
            DiagonalSplit split = shape.Kind == Kind.DiagonalWall ? shape.Split : DiagonalSplit.None;

            if (current is null)
                return BlueprintHeight.Flat(isFloor ? _defaultFloor : _defaultCeiling, split);

            SectorSurface surface = isFloor ? current.Floor : current.Ceiling;
            bool wasDiagonalWall = current.Type == SectorType.Wall && current.Floor.DiagonalSplit != DiagonalSplit.None;

            switch (shape.Kind)
            {
                case Kind.Floor when wasDiagonalWall:
                    return BlueprintHeight.Flat(SurfaceShape.Of(surface).FlatPartHeight);

                case Kind.DiagonalWall:
                    if (!wasDiagonalWall)
                        surface.DiagonalSplit = split;

                    return BlueprintHeight.Flat(SurfaceShape.Of(surface).FlatPartHeight, split);

                default:
                    surface.DiagonalSplit = DiagonalSplit.None;
                    return surface;
            }
        }

        private void CheckHeadroom(Place place, Shape shape, SectorSurface? floor, SectorSurface? ceiling)
        {
            var position = new VectorInt2(place.X, place.Z);

            // A new opening takes the heights of the other room when it is added.
            if (shape.Kind == Kind.Wall || _openings.Values.Any(cells => cells.TryGetValue(position, out var opening) && opening.Side != Opening.Wall))
                return;

            if ((floor ?? place.Current?.Floor) is not { } low || (ceiling ?? place.Current?.Ceiling) is not { } high)
                return;

            (int Floor, int Ceiling)[] heights = shape.Kind == Kind.DiagonalWall
                ? [(SurfaceShape.Of(low).FlatPartHeight, SurfaceShape.Of(high).FlatPartHeight)]
                : [(low.XnZp, high.XnZp), (low.XpZp, high.XpZp), (low.XpZn, high.XpZn), (low.XnZn, high.XnZn)];

            if (!heights.Any(static pair => pair.Floor > pair.Ceiling))
                return;

            (int floorHeight, int ceilingHeight) = heights.First(static pair => pair.Floor > pair.Ceiling);
            // The cell that changed the floor or the ceiling, else the cell that changed the sector.
            BlueprintCell blame = place.Cells().Where(static entry => entry.Grid != "plan").FirstOrDefault(entry => place.Changed(entry.Cell, entry.Drawn)).Cell;

            if (blame == default)
                blame = place.FirstChanged;

            throw At(blame,
                $"At {place.Name} the floor reaches {ClickText.Format(floorHeight)} clicks, above the ceiling at {ClickText.Format(ceilingHeight)} clicks. Lower the floor or raise "
                + "the ceiling (heights are in clicks relative to the y of the room).");
        }

        private BlueprintPortal MakePortal(KeyValuePair<char, Dictionary<VectorInt2, (Opening Side, BlueprintCell Cell)>> entry)
        {
            (char letter, Dictionary<VectorInt2, (Opening Side, BlueprintCell Cell)> cells) = entry;
            BlueprintCell first = cells.Values.Select(static value => value.Cell).OrderBy(static cell => cell.Line).ThenBy(static cell => cell.Column).First();
            Opening side = cells.Values.First().Side;
            int x0 = cells.Keys.Min(static position => position.X);
            int x1 = cells.Keys.Max(static position => position.X);
            int z0 = cells.Keys.Min(static position => position.Y);
            int z1 = cells.Keys.Max(static position => position.Y);
            var area = new RectangleInt2(x0, z0, x1, z1);

            if (cells.Count != (x1 - x0 + 1) * (z1 - z0 + 1))
            {
                throw At(first,
                    $"The sectors of the new portal {letter} do not fill a rectangle ({cells.Count} sectors within {RoomBlueprintParser.Describe(area)}). A portal covers a rectangle "
                    + "of sectors: mark each rectangle with a letter of its own.");
            }

            PortalDirection direction = side switch
            {
                Opening.Floor => PortalDirection.Floor,
                Opening.Ceiling => PortalDirection.Ceiling,
                _ => WallDirection(letter, area, first)
            };

            return new BlueprintPortal(letter, direction, area - _area.Start, first.Line, first.Column);
        }

        private PortalDirection WallDirection(char letter, RectangleInt2 area, BlueprintCell first)
        {
            bool corner = (area.X0 == _area.X0 || area.X1 == _area.X1) && (area.Y0 == _area.Y0 || area.Y1 == _area.Y1);

            if (corner)
                throw At(first, $"The new portal {letter} reaches a corner of the room; a portal in a wall leaves the corners out.");

            if (area.X0 == area.X1 && area.X0 == _area.X0)
                return PortalDirection.WallNegativeX;

            if (area.X0 == area.X1 && area.X0 == _area.X1)
                return PortalDirection.WallPositiveX;

            if (area.Y0 == area.Y1 && area.Y0 == _area.Y0)
                return PortalDirection.WallNegativeZ;

            if (area.Y0 == area.Y1 && area.Y0 == _area.Y1)
                return PortalDirection.WallPositiveZ;

            throw At(first, $"The new portal {letter} covers sectors on more than one side of the border; a portal in a wall runs along one side.");
        }

        private char LetterOf(PortalInstance portal)
            => _letters?.Of(portal) ?? PortalLetters.Overflow;

        private static Shape ShapeOf(Sector sector)
        {
            if (sector.Type == SectorType.Floor)
                return new Shape(Kind.Floor, DiagonalSplit.None);

            return sector.IsFullWall ? new Shape(Kind.Wall, DiagonalSplit.None) : new Shape(Kind.DiagonalWall, sector.Floor.DiagonalSplit);
        }

        private static SectorType TypeOf(Shape shape, bool border)
        {
            if (border)
                return SectorType.BorderWall;

            return shape.Kind == Kind.Floor ? SectorType.Floor : SectorType.Wall;
        }

        private static string Describe(Shape shape)
            => shape.Kind == Kind.Wall ? "a wall" : "a diagonal wall";

        private static string Name(Opening side)
            => side.ToString().ToLowerInvariant();

        private static bool IsLetter(string text)
            => text.Length == 1 && (PortalLetters.Letters.Contains(text[0]) || text[0] == PortalLetters.Overflow);

        private static RoomBlueprintException At(BlueprintCell cell, string reason)
            => new(cell.Line, cell.Column, reason);
    }
}
