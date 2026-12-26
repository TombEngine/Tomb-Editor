#nullable enable

using Nickelony.Toolkit.Commands;
using System.Numerics;
using System.Text;
using System.Text.Json;
using TombEditor.Commands;
using TombEditor.Commands.Blueprints;
using TombEditor.Commands.Building;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.Composition;

/// <summary>
/// One random run of the commands that shape rooms (<see cref="PortalCornerTests"/>). It keeps where each corner of the ground has to stand by what each command says it does, and compares.
/// </summary>
/// <param name="workspace">The workspace of the level.</param>
/// <param name="rig">Runs the commands.</param>
/// <param name="random">Chooses the commands and their arguments.</param>
internal sealed class PortalCornerWalk(Workspace workspace, GroupHostRig rig, Random random)
{
    // The rooms of the runs lie apart from the rooms of the fixture.
    private const int Start = 60;
    private const int Click = Level.FullClickHeight;

    // How many commands a failure lists.
    private const int Listed = 12;

    private static readonly JsonSerializerOptions s_json = new(JsonSerializerDefaults.Web);

    private readonly List<string> _log = [];
    private Dictionary<VectorInt2, Ground> _expected = [];

    private IReadOnlyList<Room> Rooms
        => [.. workspace.Level.ExistingRooms.Where(static room => room.SectorPos.X >= Start - 20)];

    /// <summary>Runs commands one after the other and compares the ground after each.</summary>
    /// <param name="steps">The number of commands.</param>
    /// <returns>What is wrong, with the last commands, or <see langword="null"/>.</returns>
    public string? Run(int steps)
    {
        _ = Build(Start, Start, random.Next(5, 9), random.Next(5, 9), random.Next(-8, 9) * Click);

        for (int step = 0; step < steps; step++)
        {
            if (IsAmbiguous())
                return null;

            Dictionary<VectorInt2, Ground> before = Read();
            int undoSteps = UndoSteps;
            _expected = new Dictionary<VectorInt2, Ground>(before);

            Action command = random.Next(26) switch
            {
                0 or 1 or 2 => BuildBeside,
                3 or 4 => Reshape,
                5 or 6 => Raise,
                7 or 8 => RaiseSmoothly,
                9 => AddPortal,
                10 => MoveAll,
                11 => Resize,
                12 => Split,
                13 => Merge,
                14 => CreateAdjoining,
                15 => Crop,
                16 => Transform,
                17 => DeletePortal,
                18 or 19 => ShapeArea,
                20 => RaiseWithBorder,
                21 or 22 => SmoothOut,
                23 => ConnectRooms,
                24 => BuildCorridor,
                _ => UndoAndRedo
            };

            command();

            if (IsAmbiguous())
                return null;

            if (FindLoosePortal() is { } loose)
                return loose + Commands();

            if (Compare() is { } difference)
                return difference + Commands();

            if (UndoSteps == undoSteps + 1 && random.Next(4) == 0 && UndoRestores(before) is { } undoDifference)
                return "After an undo or a redo: " + undoDifference + Commands();
        }

        return null;
    }

    private string Commands()
        => "\n  " + string.Join("\n  ", _log.TakeLast(Listed));

    private string? FindLoosePortal()
    {
        foreach (Room room in Rooms)
        {
            PortalInstance? loose = room.Portals.FirstOrDefault(portal => portal.AdjoiningRoom == room || !portal.AdjoiningRoom.ExistsInLevel);

            if (loose is not null)
                return $"The {loose.Direction} portal {loose.Area} of room {Slot(room)} leads to {Slot(loose.AdjoiningRoom)}, a room that is not in the level or the room itself.";
        }

        return null;
    }

    private Dictionary<VectorInt2, Ground> Read()
    {
        var ground = new Dictionary<VectorInt2, Ground>();

        foreach (Room room in Rooms)
        {
            for (int x = 1; x < room.NumXSectors - 1; x++)
            {
                for (int z = 1; z < room.NumZSectors - 1; z++)
                {
                    if (room.Sectors[x, z].Type == SectorType.Floor)
                        ground[room.SectorPos + new VectorInt2(x, z)] = Ground.Of(room, room.Sectors[x, z]);
                }
            }
        }

        return ground;
    }

    // The ground is read by its place in the world, so a run ends where two rooms have a floor at one place. It also ends where a room has grown past a wall portal, which then stands inside the
    // room and shows the other room in the middle of it, and where a floor has met the ceiling, which stops it.
    private bool IsAmbiguous()
        => Rooms.Any(static room => room.Portals.Any(portal => IsWall(portal) && portal.Area.Intersects(room.LocalArea.Inflate(-1))))
            || Rooms.Any(static room => room.Sectors.Cast<Sector>().Any(static sector => sector.Type == SectorType.Floor && sector.Floor.Max >= sector.Ceiling.Min))
            || Rooms.Sum(static room => Sectors(room, room.LocalArea.Inflate(-1)).Count(position => IsFloor(room, position))) != Read().Count;

    private static bool IsWall(PortalInstance portal)
        => portal.Direction is not (PortalDirection.Floor or PortalDirection.Ceiling);

    private string? Compare()
    {
        foreach ((VectorInt2 position, Ground actual) in Read())
        {
            if (_expected.TryGetValue(position, out Ground expected) && expected != actual)
                return $"{position}: {actual} instead of {expected}";
        }

        return null;
    }

    private string? UndoRestores(Dictionary<VectorInt2, Ground> before)
    {
        Dictionary<VectorInt2, Ground> after = Read();

        _expected = before;
        _ = rig.Run("edit.undo");
        _log.Add("edit.undo");

        if (Compare() is { } undone)
            return undone;

        _ = rig.Run("edit.redo");
        _log.Add("edit.redo");
        _expected = after;

        return Compare();
    }

    private int UndoSteps
        => workspace.Undo.Bridge.History.UndoDescriptions.Count;

    private bool Command(string id, object arguments)
    {
        string json = JsonSerializer.Serialize(arguments, s_json);
        CommandRunResult result = rig.Host.CreateRunner().RunAsync(GroupHostRig.CreateRequest(id, json)).GetAwaiter().GetResult();

        _log.Add($"{id} {json.Replace("\\n", "|", StringComparison.Ordinal)} -> {result.Outcome} {result.Message}");

        return result.Outcome == CommandRunOutcome.Completed;
    }

    private int Slot(Room room)
        => Array.IndexOf(workspace.Level.Rooms, room);

    private Room Any()
        => Rooms[random.Next(Rooms.Count)];

    private int Height()
        => random.Next(3) == 0 ? random.Next(-6, 7) : 0;

    private string Cell(int level)
    {
        int height = level + Height();

        return random.Next(4) == 0 ? $"{height}{"><^v"[random.Next(4)]}{height + random.Next(1, 4)}" : height.ToString();
    }

    private static Ground Surface(string cell)
    {
        int sign = cell.IndexOfAny("><^v".ToCharArray(), 1);

        if (sign < 0)
            return new Ground().Raised(int.Parse(cell) * Click);

        int from = int.Parse(cell[..sign]) * Click;
        int to = int.Parse(cell[(sign + 1)..]) * Click;

        return cell[sign] switch
        {
            '>' => new Ground(from, to, to, from),
            '<' => new Ground(to, from, from, to),
            '^' => new Ground(to, to, from, from),
            _ => new Ground(from, from, to, to)
        };
    }

    // Builds a room of random ground whose west border holds a portal when there is a letter.
    private bool Build(int x, int z, int width, int depth, int y, string direction = "", int level = 0)
    {
        var plan = new StringBuilder("plan\nz\\x " + string.Join(' ', Enumerable.Range(0, width)));
        var floor = new StringBuilder("\nfloor\nz\\x " + string.Join(' ', Enumerable.Range(0, width)));
        var ceiling = new StringBuilder("\nceiling\nz\\x " + string.Join(' ', Enumerable.Range(0, width)));
        var cells = new Dictionary<VectorInt2, Ground>();

        for (int row = depth - 1; row >= 0; row--)
        {
            plan.Append("\n" + row);
            floor.Append("\n" + row);
            ceiling.Append("\n" + row);

            for (int column = 0; column < width; column++)
            {
                bool border = column == 0 || row == 0 || column == width - 1 || row == depth - 1;
                bool corner = (column == 0 || column == width - 1) && (row == 0 || row == depth - 1);
                bool portal = !corner && direction switch { "west" => column == 0, "east" => column == width - 1, "south" => row == 0, "north" => row == depth - 1, _ => false };
                string cell = Cell(level);

                plan.Append(portal ? " K" : border ? " #" : " .");
                floor.Append(portal ? " K" : border ? " #" : " " + cell);
                ceiling.Append(portal ? " K" : border ? " #" : " " + (level + 24));

                if (!border)
                    cells[new VectorInt2(x + column, z + row)] = Surface(cell).Raised(y);
            }
        }

        if (!Command(BlueprintCommandIds.Build, new { blueprint = plan.ToString() + floor + ceiling, x, y, z, name = "R" + _log.Count }))
            return false;

        foreach ((VectorInt2 position, Ground ground) in cells)
            _expected[position] = ground;

        return true;
    }

    private void BuildBeside()
    {
        Room room = Any();
        int width = random.Next(4, 9);
        int depth = random.Next(4, 9);
        int y = room.Position.Y + random.Next(-8, 9) * Click;
        int level = (room.Position.Y - y) / Click;
        int alongX = room.SectorPos.X + random.Next(-2, 3);
        int alongZ = room.SectorPos.Y + random.Next(-2, 3);

        (int x, int z, string direction) = random.Next(4) switch
        {
            0 => (room.SectorPos.X + room.NumXSectors - 2, alongZ, "west"),
            1 => (room.SectorPos.X - width + 2, alongZ, "east"),
            2 => (alongX, room.SectorPos.Y + room.NumZSectors - 2, "south"),
            _ => (alongX, room.SectorPos.Y - depth + 2, "north")
        };

        var area = new RectangleInt2(x + 1, z + 1, x + width - 2, z + depth - 2);

        if (Rooms.Any(other => other.WorldArea.Inflate(-1).Intersect(area) is { Width: >= 0, Height: >= 0 }))
            return;

        if (!Build(x, z, width, depth, y, random.Next(2) == 0 ? direction : string.Empty, level))
            _ = Build(x, z, width, depth, y, string.Empty, level);
    }

    private void Reshape()
    {
        Room room = Any();
        int x0 = random.Next(1, room.NumXSectors - 1);
        int x1 = random.Next(x0, room.NumXSectors - 1);
        int z0 = random.Next(1, room.NumZSectors - 1);
        int z1 = random.Next(z0, room.NumZSectors - 1);
        var floor = new StringBuilder("floor\nz\\x " + string.Join(' ', Enumerable.Range(x0, x1 - x0 + 1)));
        var cells = new Dictionary<VectorInt2, Ground>();

        for (int z = z1; z >= z0; z--)
        {
            floor.Append("\n" + z);

            for (int x = x0; x <= x1; x++)
            {
                string cell = room.Sectors[x, z].Type == SectorType.Floor ? Cell(0) : "#";
                floor.Append(" " + cell);

                if (cell != "#")
                    cells[room.SectorPos + new VectorInt2(x, z)] = Surface(cell).Raised(room.Position.Y);
            }
        }

        if (!Command(BlueprintCommandIds.Build, new { blueprint = floor.ToString(), room = Slot(room) }))
            return;

        foreach ((VectorInt2 position, Ground ground) in cells)
            _expected[position] = ground;
    }

    private (Room Room, RectangleInt2 Area, object Argument) Region(bool withBorder)
    {
        Room room = Any();
        int edge = withBorder ? 0 : 1;
        int x0 = random.Next(edge, room.NumXSectors - edge);
        int x1 = random.Next(x0, room.NumXSectors - edge);
        int z0 = random.Next(edge, room.NumZSectors - edge);
        int z1 = random.Next(z0, room.NumZSectors - edge);

        return (room, new RectangleInt2(x0, z0, x1, z1), new { x0, z0, x1, z1 });
    }

    private void Raise()
    {
        (Room room, RectangleInt2 area, object argument) = Region(withBorder: false);
        string arrow = new[] { "entireFace", "entireFace", "edgeN", "edgeE", "cornerNW", "cornerSE" }[random.Next(6)];
        int amount = (random.Next(2) == 0 ? 1 : -1) * random.Next(1, 5) * Click;

        if (!Command(SectorCommandIds.Raise, new { room = Slot(room), area = argument, amount, arrow }))
            return;

        foreach (VectorInt2 position in Sectors(room, area))
        {
            if (IsFloor(room, position) && _expected.TryGetValue(position, out Ground ground))
            {
                _expected[position] = arrow switch
                {
                    "entireFace" => ground.Raised(amount),
                    "edgeN" => ground.Raised(amount, true, true, false, false),
                    "edgeE" => ground.Raised(amount, false, true, true, false),
                    "cornerNW" => ground.Raised(amount, true, false, false, false),
                    _ => ground.Raised(amount, false, false, true, false)
                };
            }
        }
    }

    // The corners of the sectors around the area that touch it move with it, in this room and, where a portal opens, in the next one.
    private void RaiseSmoothly()
    {
        (Room room, RectangleInt2 area, object argument) = Region(withBorder: false);
        int amount = (random.Next(2) == 0 ? 1 : -1) * random.Next(1, 5) * Click;

        VectorInt2 first = room.SectorPos + area.Start;
        VectorInt2 last = room.SectorPos + area.End + new VectorInt2(1, 1);

        // An area of walls only smooths into the walls around it.
        if (!Command(SectorCommandIds.Raise, new { room = Slot(room), area = argument, amount, smooth = true }) || !Sectors(room, area).Any(position => IsFloor(room, position)))
            return;

        foreach (VectorInt2 position in _expected.Keys.ToList())
        {
            if (room.GetSectorTryThroughPortal(position - room.SectorPos).Sector?.Type != SectorType.Floor)
                continue;

            _expected[position] = _expected[position].Raised(amount, Touches(0, 1), Touches(1, 1), Touches(1, 0), Touches(0, 0));

            bool Touches(int x, int z)
                => position.X + x >= first.X && position.X + x <= last.X && position.Y + z >= first.Y && position.Y + z <= last.Y;
        }
    }

    private static bool IsFloor(Room room, VectorInt2 position)
        => room.GetSectorTry(position - room.SectorPos)?.Type == SectorType.Floor;

    private static IEnumerable<VectorInt2> Sectors(Room room, RectangleInt2 area)
    {
        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
                yield return room.SectorPos + new VectorInt2(x, z);
        }
    }

    private void AddPortal()
    {
        Room room = Any();
        Room other = Any();
        RectangleInt2 shared = room.WorldArea.Intersect(other.WorldArea);

        if (room == other || shared.Width < 0 || shared.Height < 0)
            return;

        RectangleInt2 area = shared - room.SectorPos;

        if (area.Width == 1)
            area = new RectangleInt2(area.X0 == 0 ? 0 : area.X1, area.Y0 + 1, area.X0 == 0 ? 0 : area.X1, area.Y1 - 1);
        else if (area.Height == 1)
            area = new RectangleInt2(area.X0 + 1, area.Y0 == 0 ? 0 : area.Y1, area.X1 - 1, area.Y0 == 0 ? 0 : area.Y1);
        else
            return;

        _ = Command(SectorCommandIds.AddPortal, new { room = Slot(room), area = new { x0 = area.X0, z0 = area.Y0, x1 = area.X1, z1 = area.Y1 } });
    }

    private void ConnectRooms()
    {
        Room room = Any();
        Room other = Any();

        if (room != other)
            _ = Command(BuildingCommandIds.ConnectRooms, new { from = Slot(room), to = Slot(other) });
    }

    private void BuildCorridor()
    {
        Room room = Any();
        Room other = Any();

        if (room != other)
            _ = Command(BuildingCommandIds.Corridor, new { from = Slot(room), to = Slot(other), height = random.Next(3, 7) * Click });
    }

    private void MoveAll()
    {
        Dictionary<Room, VectorInt3> positions = Rooms.ToDictionary(static room => room, static room => room.Position);
        Dictionary<VectorInt2, Room> owners = [];

        foreach (Room room in Rooms)
        {
            foreach (VectorInt2 position in Sectors(room, new RectangleInt2(1, 1, room.NumXSectors - 2, room.NumZSectors - 2)))
                owners[position] = room;
        }

        if (!Command(RoomCommandIds.Move, new { rooms = Rooms.Select(Slot).ToArray(), x = random.Next(-1, 2), y = random.Next(-4, 5) * Click, z = random.Next(-1, 2) }))
            return;

        var moved = new Dictionary<VectorInt2, Ground>();

        foreach ((VectorInt2 position, Ground ground) in _expected)
        {
            VectorInt3 by = owners[position].Position - positions[owners[position]];
            moved[position + new VectorInt2(by.X, by.Z)] = ground.Raised(by.Y);
        }

        _expected = moved;
    }

    private void Resize()
    {
        Room room = Any();
        int[] sides = [0, 0, 0, 0];
        sides[random.Next(4)] = random.Next(-1, 2);

        _ = Command(RoomCommandIds.Resize, new { room = Slot(room), west = sides[0], east = sides[1], south = sides[2], north = sides[3], useFloor = false, removeOutside = true });
    }

    private void Split()
    {
        (Room room, _, object argument) = Region(withBorder: false);

        _ = Command(RoomCommandIds.Split, new { room = Slot(room), area = argument });
    }

    private void Merge()
    {
        Room room = Any();

        if (room.Portals.Select(static portal => portal.AdjoiningRoom).Distinct().FirstOrDefault() is { } other)
            _ = Command(RoomCommandIds.Merge, new { rooms = new[] { Slot(room), Slot(other) } });
    }

    private void CreateAdjoining()
    {
        Room room = Any();
        (string side, RectangleInt2 area) = random.Next(4) switch
        {
            0 => ("left", new RectangleInt2(0, 1, 0, room.NumZSectors - 2)),
            1 => ("right", new RectangleInt2(room.NumXSectors - 1, 1, room.NumXSectors - 1, room.NumZSectors - 2)),
            2 => ("front", new RectangleInt2(1, room.NumZSectors - 1, room.NumXSectors - 2, room.NumZSectors - 1)),
            _ => ("back", new RectangleInt2(1, 0, room.NumXSectors - 2, 0))
        };

        RectangleInt2 world = area + room.SectorPos;

        // The new room lies in free space.
        RectangleInt2 taken = side switch
        {
            "left" => new RectangleInt2(world.X0 - 3, world.Y0, world.X0, world.Y1),
            "right" => new RectangleInt2(world.X1, world.Y0, world.X1 + 3, world.Y1),
            "front" => new RectangleInt2(world.X0, world.Y1, world.X1, world.Y1 + 3),
            _ => new RectangleInt2(world.X0, world.Y0 - 3, world.X1, world.Y0)
        };

        if (Read().Keys.Any(taken.Contains))
            return;

        _ = Command(RoomCommandIds.CreateAdjoining, new { room = Slot(room), side, area = new { x0 = area.X0, z0 = area.Y0, x1 = area.X1, z1 = area.Y1 }, depth = 4 });
    }

    private void Crop()
    {
        (Room room, RectangleInt2 area, object argument) = Region(withBorder: true);

        if (area.Width >= 2 && area.Height >= 2)
            _ = Command(RoomCommandIds.Crop, new { room = Slot(room), area = argument, removeOutside = true });
    }

    // The rooms turn round the middle of all of them, so the ground is compared as the set of its corners.
    private void Transform()
    {
        Dictionary<Vector3, int> before = Points();

        if (!Command(RoomCommandIds.Transform, new { rooms = Rooms.Select(Slot).ToArray(), transformation = new[] { "rotateClockwise", "mirrorX", "mirrorZ" }[random.Next(3)], removeOutsidePortals = true }))
            return;

        if (!before.Values.Order().SequenceEqual(Points().Values.Order()) || !Heights(before).SequenceEqual(Heights(Points())))
            throw new InvalidOperationException("The transformation changed the ground.\n" + string.Join('\n', _log.TakeLast(Listed)));

        _expected = Read();

        static IEnumerable<string> Heights(Dictionary<Vector3, int> points)
            => points.Select(static point => point.Key.Y + "x" + point.Value).Order(StringComparer.Ordinal);
    }

    // How many floors have a corner at each point of the world.
    private Dictionary<Vector3, int> Points()
        => Read().SelectMany(static entry => new[]
            {
                new Vector3(entry.Key.X, entry.Value.XnZn, entry.Key.Y),
                new Vector3(entry.Key.X + 1, entry.Value.XpZn, entry.Key.Y),
                new Vector3(entry.Key.X, entry.Value.XnZp, entry.Key.Y + 1),
                new Vector3(entry.Key.X + 1, entry.Value.XpZp, entry.Key.Y + 1)
            }).GroupBy(static point => point).ToDictionary(static group => group.Key, static group => group.Count());

    private void DeletePortal()
    {
        if (Any().Portals.FirstOrDefault() is not { } portal)
            return;

        _log.Add($"delete the {portal.Direction} portal of room {Slot(portal.Room)}");
        portal.Room.RemoveObject(workspace.Level, portal);
    }

    // The commands that work on the area only: the ground beside it stays.
    private void ShapeArea()
    {
        (Room room, RectangleInt2 area, object argument) = Region(withBorder: true);
        string id = new[] { SectorCommandIds.Average, SectorCommandIds.Flatten, SectorCommandIds.Realign, SectorCommandIds.ConvertToQuads, SectorCommandIds.Reset, SectorCommandIds.Randomize }[random.Next(6)];

        object arguments = id switch
        {
            SectorCommandIds.Randomize => new { room = Slot(room), area = argument, surface = "floor", direction = "up", seed = random.Next(100) },
            SectorCommandIds.Reset => new { room = Slot(room), area = argument },
            _ => new { room = Slot(room), area = argument, surface = "floor" }
        };

        if (!Command(id, arguments))
            return;

        Dictionary<VectorInt2, Ground> after = Read();

        foreach (VectorInt2 position in Sectors(room, area).Where(position => IsFloor(room, position)))
            _expected[position] = after[position];
    }

    // A border sector with a portal shows the floor of the next room, which moves with it.
    private void RaiseWithBorder()
    {
        (Room room, RectangleInt2 area, object argument) = Region(withBorder: true);
        int amount = random.Next(1, 5) * Click;

        if (!Command(SectorCommandIds.Raise, new { room = Slot(room), area = argument, amount, arrow = "cornerNW" }))
            return;

        foreach (VectorInt2 position in Sectors(room, area))
        {
            if (room.GetSectorTryThroughPortal(position - room.SectorPos).Sector?.Type == SectorType.Floor)
                _expected[position] = _expected[position].Raised(amount, true, false, false, false);
        }
    }

    // Corners that meet in the world still meet after a smoothing, and ground that was level stays level.
    private void SmoothOut()
    {
        (Room room, RectangleInt2 area, object argument) = Region(withBorder: false);
        Dictionary<VectorInt2, Ground> before = Read();

        if (!Command(SectorCommandIds.Smooth, new { room = Slot(room), area = argument, surface = "floor" }))
            return;

        Dictionary<VectorInt2, Ground> after = Read();
        int lowest = before.Values.Min(static ground => Math.Min(Math.Min(ground.XnZp, ground.XpZp), Math.Min(ground.XpZn, ground.XnZn)));
        int highest = before.Values.Max(static ground => Math.Max(Math.Max(ground.XnZp, ground.XpZp), Math.Max(ground.XpZn, ground.XnZn)));

        foreach ((VectorInt2 position, Ground ground) in after)
        {
            bool outside = new[] { ground.XnZp, ground.XpZp, ground.XpZn, ground.XnZn }.Any(height => height < lowest || height > highest);

            _expected[position] = outside ? before[position] : ground;
        }
    }

    private void UndoAndRedo()
    {
        if (rig.Run("edit.undo").Outcome != CommandRunOutcome.Completed)
            return;

        _ = rig.Run("edit.redo");
    }
}
