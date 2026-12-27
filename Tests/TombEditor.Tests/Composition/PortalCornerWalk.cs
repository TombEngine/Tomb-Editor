#nullable enable

using System.Numerics;
using TombEditor.Commands;
using TombEditor.Rooms;
using TombEditor.SectorEditing;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Utils;

namespace TombEditor.Tests.Composition;

/// <summary>
/// One random run of the commands that shape rooms (<see cref="PortalCornerTests"/>). It keeps where each corner of the ground has to stand by what each command says it does, and compares.
/// </summary>
/// <param name="workspace">The workspace of the level.</param>
/// <param name="random">Chooses the commands and their arguments.</param>
internal sealed class PortalCornerWalk(Workspace workspace, Random random)
{
    // The rooms of the runs lie apart from the rooms of the fixture.
    private const int Start = 60;
    private const int Click = Level.FullClickHeight;

    // How many commands a failure lists.
    private const int Listed = 12;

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

            Action command = random.Next(24) switch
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
        workspace.Undo.Undo();
        _log.Add("undo");

        if (Compare() is { } undone)
            return undone;

        workspace.Undo.Redo();
        _log.Add("redo");
        _expected = after;

        return Compare();
    }

    private int UndoSteps
        => workspace.Undo.Bridge.History.UndoDescriptions.Count;

    private SectorServices Sectoring
        => workspace.Get<SectorServices>();

    // Runs a command and logs it. A refused command changes nothing; the level itself refuses a portal over another one with an ApplicationException.
    private bool Command(string text, Action run)
        => Command(text, () =>
        {
            run();
            return true;
        });

    private bool Command(string text, Func<bool> run)
    {
        string outcome;
        bool isDone = false;

        try
        {
            isDone = run();
            outcome = isDone ? "done" : "declined";
        }
        catch (Exception refusal) when (refusal is CommandRefusedException or ApplicationException)
        {
            outcome = refusal.Message;
        }

        _log.Add($"{text} -> {outcome}");

        return isDone;
    }

    private int Slot(Room room)
        => Array.IndexOf(workspace.Level.Rooms, room);

    private Room Any()
        => Rooms[random.Next(Rooms.Count)];

    private int Height()
        => random.Next(3) == 0 ? random.Next(-6, 7) : 0;

    // The ground of a sector: flat at a random height, or a slope to one of the four sides.
    private Ground Cell(int level)
    {
        int from = (level + Height()) * Click;

        if (random.Next(4) != 0)
            return new Ground().Raised(from);

        int to = from + (random.Next(1, 4) * Click);

        return random.Next(4) switch
        {
            0 => new Ground(from, to, to, from),
            1 => new Ground(to, from, from, to),
            2 => new Ground(to, to, from, from),
            _ => new Ground(from, from, to, to)
        };
    }

    // Makes a room of random ground.
    private Room Build(int x, int z, int width, int depth, int y, int level = 0)
    {
        Level target = workspace.Level;
        var room = new Room(target, width, depth, Vector3.One, "R" + _log.Count) { Position = new VectorInt3(x, y, z) };

        for (int column = 1; column < width - 1; column++)
        {
            for (int row = 1; row < depth - 1; row++)
            {
                Ground ground = Cell(level);

                Give(room.Sectors[column, row], ground);
                room.Sectors[column, row].Ceiling.SetHeight((level + 24) * Click);
                _expected[new VectorInt2(x + column, z + row)] = ground.Raised(y);
            }
        }

        using var undo = new RoomStructureUndoInstance(workspace.Undo, []);

        target.AssignRoomToFree(room);
        room.Rebuild(false);
        undo.Push();
        _log.Add($"build a room of {width} by {depth} at {room.Position}");

        return room;
    }

    private static void Give(Sector sector, Ground ground)
    {
        sector.Floor.XnZp = ground.XnZp;
        sector.Floor.XpZp = ground.XpZp;
        sector.Floor.XpZn = ground.XpZn;
        sector.Floor.XnZn = ground.XnZn;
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

        (int x, int z) = random.Next(4) switch
        {
            0 => (room.SectorPos.X + room.NumXSectors - 2, alongZ),
            1 => (room.SectorPos.X - width + 2, alongZ),
            2 => (alongX, room.SectorPos.Y + room.NumZSectors - 2),
            _ => (alongX, room.SectorPos.Y - depth + 2)
        };

        var area = new RectangleInt2(x + 1, z + 1, x + width - 2, z + depth - 2);

        if (Rooms.Any(other => other.WorldArea.Inflate(-1).Intersect(area) is { Width: >= 0, Height: >= 0 }))
            return;

        Room built = Build(x, z, width, depth, y, level);

        if (random.Next(2) == 0)
            AddPortal(built, room);
    }

    private void Reshape()
    {
        Room room = Any();
        int x0 = random.Next(1, room.NumXSectors - 1);
        int x1 = random.Next(x0, room.NumXSectors - 1);
        int z0 = random.Next(1, room.NumZSectors - 1);
        int z1 = random.Next(z0, room.NumZSectors - 1);
        var area = new RectangleInt2(x0, z0, x1, z1);

        _ = Command($"reshape room {Slot(room)} at {area}", () =>
        {
            _ = workspace.Undo.RecordGeometry([room], () =>
            {
                foreach (VectorInt2 position in Sectors(room, area).Where(position => IsFloor(room, position)))
                {
                    Ground ground = Cell(0);

                    Give(room.GetSector(position - room.SectorPos), ground);
                    _expected[position] = ground.Raised(room.Position.Y);
                }
            });

            workspace.Get<RoomRebuild>().RebuildArea(room, area);
        });
    }

    private (Room Room, RectangleInt2 Area) Region(bool withBorder)
    {
        Room room = Any();
        int edge = withBorder ? 0 : 1;
        int x0 = random.Next(edge, room.NumXSectors - edge);
        int x1 = random.Next(x0, room.NumXSectors - edge);
        int z0 = random.Next(edge, room.NumZSectors - edge);
        int z1 = random.Next(z0, room.NumZSectors - edge);

        return (room, new RectangleInt2(x0, z0, x1, z1));
    }

    private void Raise()
    {
        (Room room, RectangleInt2 area) = Region(withBorder: false);
        ArrowType arrow = new[] { ArrowType.EntireFace, ArrowType.EntireFace, ArrowType.EdgeN, ArrowType.EdgeE, ArrowType.CornerNW, ArrowType.CornerSE }[random.Next(6)];
        int amount = (random.Next(2) == 0 ? 1 : -1) * random.Next(1, 5) * Click;

        if (!Raise(room, area, amount, smooth: false, arrow))
            return;

        foreach (VectorInt2 position in Sectors(room, area))
        {
            if (IsFloor(room, position) && _expected.TryGetValue(position, out Ground ground))
            {
                _expected[position] = arrow switch
                {
                    ArrowType.EntireFace => ground.Raised(amount),
                    ArrowType.EdgeN => ground.Raised(amount, true, true, false, false),
                    ArrowType.EdgeE => ground.Raised(amount, false, true, true, false),
                    ArrowType.CornerNW => ground.Raised(amount, true, false, false, false),
                    _ => ground.Raised(amount, false, false, true, false)
                };
            }
        }
    }

    // The corners of the sectors around the area that touch it move with it, in this room and, where a portal opens, in the next one.
    private void RaiseSmoothly()
    {
        (Room room, RectangleInt2 area) = Region(withBorder: false);
        int amount = (random.Next(2) == 0 ? 1 : -1) * random.Next(1, 5) * Click;

        VectorInt2 first = room.SectorPos + area.Start;
        VectorInt2 last = room.SectorPos + area.End + new VectorInt2(1, 1);

        // An area of walls only smooths into the walls around it.
        if (!Raise(room, area, amount, smooth: true, ArrowType.EntireFace) || !Sectors(room, area).Any(position => IsFloor(room, position)))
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

    private bool Raise(Room room, RectangleInt2 area, int amount, bool smooth, ArrowType arrow)
        => Command($"raise room {Slot(room)} at {area} by {amount}, {arrow}, smooth {smooth}", () => Sectoring.Raise(room, area, amount, SectorVerticalPart.QA, smooth, false, arrow));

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
        => AddPortal(Any(), Any());

    private void AddPortal(Room room, Room other)
    {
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

        _ = Command($"add a portal to room {Slot(room)} at {area}", () => Sectoring.AddPortal(room, area, null));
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

        var delta = new VectorInt3(random.Next(-1, 2), random.Next(-4, 5) * Click, random.Next(-1, 2));

        if (!Command($"move the rooms by {delta}", () => workspace.Get<RoomServices>().Move(Rooms, delta)))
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

        RectangleInt2 area = RoomResize.NewArea(room.SectorSize, new RoomSides(sides[0], sides[1], sides[2], sides[3]));

        if (area != room.LocalArea && area.Width >= 2 && area.Height >= 2)
            _ = Command($"resize room {Slot(room)} to {area}", () => workspace.Get<RoomCropping>().Crop(room, area, false));
    }

    private void Split()
    {
        (Room room, RectangleInt2 area) = Region(withBorder: false);

        _ = Command($"split room {Slot(room)} at {area}", () => _ = workspace.Get<RoomSplitting>().Split(room, area));
    }

    private void Merge()
    {
        Room room = Any();

        if (room.Portals.Select(static portal => portal.AdjoiningRoom).Distinct().FirstOrDefault() is { } other)
            _ = Command($"merge room {Slot(room)} with room {Slot(other)}", () => workspace.Get<RoomMerging>().Merge([room, other], static _ => false, static (_, _) => false) is not null);
    }

    private void CreateAdjoining()
    {
        Room room = Any();
        (PortalDirection side, RectangleInt2 area) = random.Next(4) switch
        {
            0 => (PortalDirection.WallNegativeX, new RectangleInt2(0, 1, 0, room.NumZSectors - 2)),
            1 => (PortalDirection.WallPositiveX, new RectangleInt2(room.NumXSectors - 1, 1, room.NumXSectors - 1, room.NumZSectors - 2)),
            2 => (PortalDirection.WallPositiveZ, new RectangleInt2(1, room.NumZSectors - 1, room.NumXSectors - 2, room.NumZSectors - 1)),
            _ => (PortalDirection.WallNegativeZ, new RectangleInt2(1, 0, room.NumXSectors - 2, 0))
        };

        RectangleInt2 world = area + room.SectorPos;

        // The new room lies in free space.
        RectangleInt2 taken = side switch
        {
            PortalDirection.WallNegativeX => new RectangleInt2(world.X0 - 3, world.Y0, world.X0, world.Y1),
            PortalDirection.WallPositiveX => new RectangleInt2(world.X1, world.Y0, world.X1 + 3, world.Y1),
            PortalDirection.WallPositiveZ => new RectangleInt2(world.X0, world.Y1, world.X1, world.Y1 + 3),
            _ => new RectangleInt2(world.X0, world.Y0 - 3, world.X1, world.Y0)
        };

        if (Read().Keys.Any(taken.Contains))
            return;

        _ = Command($"make a room beside room {Slot(room)} at {area}", () => _ = workspace.Get<AdjoiningRooms>().Make(room, new SectorSelection { Region = area }, side, true, 4));
    }

    private void Crop()
    {
        (Room room, RectangleInt2 area) = Region(withBorder: true);

        if (area.Width >= 2 && area.Height >= 2)
            _ = Command($"crop room {Slot(room)} to {area}", () => workspace.Get<RoomCropping>().Crop(room, area, false));
    }

    // The rooms turn round the middle of all of them, so the ground is compared as the set of its corners.
    private void Transform()
    {
        Dictionary<Vector3, int> before = Points();

        RectTransformation transformation = new[]
        {
            new RectTransformation { QuadrantRotation = -1 },
            new RectTransformation { MirrorX = true },
            new RectTransformation { MirrorX = true, QuadrantRotation = 2 }
        }[random.Next(3)];

        if (!Command($"turn the rooms by {transformation.QuadrantRotation}, mirrored {transformation.MirrorX}", () => workspace.Get<RoomTransforms>().Transform(Rooms, transformation, static _ => true) is not null))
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
        (Room room, RectangleInt2 area) = Region(withBorder: true);
        int seed = random.Next(100);

        int kind = random.Next(6);

        bool isDone = Command($"shape the area {area} of room {Slot(room)} in the way {kind}", () =>
        {
            switch (kind)
            {
                case 0: Sectoring.Average(room, area, SectorLayer.Floor, Click); break;
                case 1: Sectoring.Flatten(room, area, SectorLayer.Floor); break;
                case 2: Sectoring.Realign(room, area, SectorLayer.Floor, Click); break;
                case 3: Sectoring.ConvertToQuads(room, area, SectorLayer.Floor, Click); break;
                case 4: Sectoring.Reset(room, area); break;
                default:
                    // With a seed, so that a failure can be repeated.
                    _ = workspace.Undo.RecordGeometry([room], () => SurfaceHeightEdits.SmoothRandom(room, area, 1.0f, SectorVerticalPart.QA, new Random(seed), Click));
                    workspace.Get<RoomRebuild>().RebuildArea(room, area);
                    break;
            }
        });

        if (!isDone)
            return;

        Dictionary<VectorInt2, Ground> after = Read();

        foreach (VectorInt2 position in Sectors(room, area).Where(position => IsFloor(room, position)))
            _expected[position] = after[position];
    }

    // A border sector with a portal shows the floor of the next room, which moves with it.
    private void RaiseWithBorder()
    {
        (Room room, RectangleInt2 area) = Region(withBorder: true);
        int amount = random.Next(1, 5) * Click;

        if (!Raise(room, area, amount, smooth: false, ArrowType.CornerNW))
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
        (Room room, RectangleInt2 area) = Region(withBorder: false);
        Dictionary<VectorInt2, Ground> before = Read();

        if (!Command($"smooth room {Slot(room)} at {area}", () => Sectoring.Smooth(room, area, SectorLayer.Floor, Click)))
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
        if (!workspace.Undo.UndoPossible)
            return;

        workspace.Undo.Undo();
        workspace.Undo.Redo();
        _log.Add("undo and redo");
    }
}
