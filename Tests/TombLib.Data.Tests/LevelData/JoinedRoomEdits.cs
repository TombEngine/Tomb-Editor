using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TestSupport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// What the level data makes of edits of rooms that hang together, as text: a room with random shapes (<see cref="RandomRooms"/>) that has portals to rooms beside, above and below it, flip rooms,
/// ghost blocks, triggers and objects. The edits move heights, resize, split and copy the room and repair the portals around it, and the rooms answer about slopes, extra splits and portals.
/// </summary>
/// <remarks>The engine catalogs must be loaded. The same rooms are made on every machine.</remarks>
internal static class JoinedRoomEdits
{
    private const int Click = Level.FullClickHeight;
    private const int Size = RandomRooms.Size;
    private const int Last = Size - 1;
    private const int Seeds = 16;
    private const int SlopeSeeds = 160;
    private const int StoreyHeight = 16 * Click;

    private static readonly SectorVerticalPart[] s_surfaces = [SectorVerticalPart.QA, SectorVerticalPart.WS];
    private static readonly SectorVerticalPart[] s_splits = [SectorVerticalPart.Floor2, SectorVerticalPart.Ceiling2, SectorVerticalPart.Floor3, SectorVerticalPart.Ceiling3];

    /// <summary>Runs every edit on rooms of its own and writes a line for each.</summary>
    public static string Describe()
        => string.Join("\n", Answers().Concat(HeightEdits()).Concat(RoomEdits()).Concat(PortalEdits()));

    private static IEnumerable<string> Answers()
    {
        foreach (TRVersion.Game game in new[] { TRVersion.Game.TR4, TRVersion.Game.TombEngine })
        {
            string[] slopes = [.. ForRooms(rooms => rooms.Level.ExistingRooms.SelectMany(room => Inside(room).Select(position => IllegalSlopes.IsAt(room, position.X, position.Y) ? "illegal" : "legal")), game, SlopeSeeds)];

            yield return $"illegal slopes in {game}: {slopes.Count(static slope => slope == "illegal")} of {TextChecksum.OfLines(slopes)}";
        }

        yield return Line("extra splits", rooms => rooms.Level.ExistingRooms.SelectMany(room => All(room).Select(position =>
            string.Join(",", ExtraSplits.GetValidFloorSplits(room, position.X, position.Y)) + " " + string.Join(",", ExtraSplits.GetValidCeilingSplits(room, position.X, position.Y)))));

        foreach (SectorVerticalPart part in s_surfaces.Concat(s_splits))
        {
            string[] places = [.. ForRooms(rooms => rooms.Level.ExistingRooms.SelectMany(room => All(room).Select(position =>
            {
                int neighborHeight;
                bool isInVoid = part.IsOnFloor() ? ExtraSplits.IsFloorSplitInVoid(room, part, position.X, position.Y, out neighborHeight) : ExtraSplits.IsCeilingSplitInVoid(room, part, position.X, position.Y, out neighborHeight);

                return $"{isInVoid} {neighborHeight}";
            })))];

            yield return $"whether {part} is in the void: {places.Count(static place => place.StartsWith("True", StringComparison.Ordinal))} of {TextChecksum.OfLines(places)}";
        }

        foreach (bool includeGhostBlock in new[] { false, true })
        {
            string[] connections = [.. ForRooms(rooms => rooms.Level.ExistingRooms.SelectMany(room => All(room).SelectMany(position => new[]
            {
                Text(PortalConnections.OfFloor(room, position, includeGhostBlock)), Text(PortalConnections.OfCeiling(room, position, includeGhostBlock))
            })))];

            string counts = string.Join(", ", Enum.GetNames<RoomConnectionType>().Select(name => $"{name} {connections.Count(connection => connection.StartsWith(name + " ", StringComparison.Ordinal))}"));

            yield return $"portals {(includeGhostBlock ? "with" : "without")} ghost blocks: {counts}, {TextChecksum.OfLines(connections)}";
        }

        yield return Line("sectors below", static rooms => rooms.Level.ExistingRooms.SelectMany(room => All(room).Select(position =>
        {
            RoomSectorPair lowest = room.ProbeLowestSector(position.X, position.Y);
            return $"{lowest.Room} {lowest.SectorPosition}";
        })));

        // The rooms that an edit of one sector builds anew have no light afterwards.
        yield return Line("rooms that an edit builds", static rooms => All(rooms.Middle).Select(position =>
        {
            foreach (Room room in rooms.Level.ExistingRooms)
                room.RebuildLighting(highQualityLighting: false);

            rooms.Middle.SmartBuildGeometry(new RectangleInt2(position, position), relight: false);

            return string.Join(", ", rooms.Level.ExistingRooms.Where(static room => room.PendingRelight));
        }));
    }

    private static IEnumerable<string> HeightEdits()
    {
        // The edits change nothing but the shape of the sectors, so they share the rooms and each of them begins with the shape that the rooms were made with.
        Rooms[] all = [.. Enumerable.Range(0, Seeds).Select(static seed => new Rooms(seed, TRVersion.Game.TombEngine))];
        Sector[][] shapes = [.. all.Select(static rooms => rooms.Middle.Sectors.Cast<Sector>().Select(static sector => sector.Clone()).ToArray())];

        foreach (SectorVerticalPart part in s_surfaces.Concat(s_splits))
        {
            foreach (int increment in new[] { Click, -Click, 5 * Click, -Click / 2 })
            {
                foreach (bool isStep in new[] { false, true })
                {
                    string name = $"move {(isStep ? "the step half of " : string.Empty)}{part} by {increment}";

                    yield return EditSectors(name, (room, x, z) => SectorHeights.Raise(room, x, z, part, increment, isStep));
                    yield return EditSectors(name + " step by step", (room, x, z) => SectorHeights.RaiseStepWise(room, x, z, part, isStep, increment));
                    yield return EditSectors(name + " step by step and turn the step round", (room, x, z) => SectorHeights.RaiseStepWise(room, x, z, part, isStep, increment, autoSwitch: true));
                }

                yield return EditSectors($"move the corners of {part} by {increment} for each corner more", (room, x, z) =>
                {
                    for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
                        SectorHeights.ChangeCorner(room, x, z, part, corner, increment * (int)corner);
                });
            }

            foreach (RectangleInt2 area in new RectangleInt2[] { new(0, 0, Last, Last), new(1, 1, 2, 3), new(3, 2, Last, 2) })
            {
                yield return Edit($"move the corners of the grid in {area} for {part}", room =>
                {
                    for (int x = -1; x <= Size; x++)
                    {
                        for (int z = -1; z <= Size; z++)
                            SectorHeights.ChangeGridPoint(room, x, z, part, (x + z) * Click, area);
                    }
                });
            }
        }

        string EditSectors(string name, Action<Room, int, int> edit)
            => Edit(name, room =>
            {
                foreach (VectorInt2 position in All(room))
                    edit(room, position.X, position.Y);
            });

        string Edit(string name, Action<Room> edit)
            => $"{name}: {TextChecksum.OfLines(all.Zip(shapes).SelectMany(entry =>
            {
                Room room = entry.First.Middle;

                foreach ((Sector sector, Sector shape) in room.Sectors.Cast<Sector>().Zip(entry.Second))
                {
                    sector.Floor = shape.Floor;
                    sector.Ceiling = shape.Ceiling;
                    sector.ExtraFloorSplits.Clear();
                    sector.ExtraFloorSplits.AddRange(shape.ExtraFloorSplits.Select(static split => (SectorSplit)split.Clone()));
                    sector.ExtraCeilingSplits.Clear();
                    sector.ExtraCeilingSplits.AddRange(shape.ExtraCeilingSplits.Select(static split => (SectorSplit)split.Clone()));
                }

                edit(room);

                return All(room).Select(position => SectorText.Describe(room.GetSector(position)));
            }))}";
    }

    // The side with the wall portal never grows here: whether such a portal stays in the old wall is no matter of these edits.
    private static IEnumerable<string> RoomEdits()
    {
        (string Name, RectangleInt2 Area, bool? UseFloor)[] sizes =
        [
            ("cut a room", new(1, 1, 3, Last), false), ("cut a room and keep the floor", new(0, 1, 3, 3), true), ("enlarge a room", new(-2, -1, Last, 6), true),
            ("enlarge a room with walls", new(-1, 0, Last, Last), false), ("cut a room on one side and enlarge it on another", new(2, -3, Last, 3), true),
            ("move the floor and the ceiling of a room", new(0, 0, Last, Last), null)
        ];

        foreach ((string name, RectangleInt2 area, bool? useFloor) in sizes)
        {
            yield return Line(name, rooms =>
            {
                foreach (Room version in rooms.Middle.Versions)
                    RoomArea.Resize(version, rooms.Level, area, Click, 14 * Click, useFloor);

                return Dump(rooms);
            });
        }

        RectangleInt2[] parts = [new(0, 0, 2, Last), new(2, 0, Last, Last), new(0, 0, Last, 2), new(0, 2, Last, Last), new(1, 1, 3, 3), new(0, 1, 2, 3), new(0, 0, Last, Last)];

        foreach (RectangleInt2 area in parts)
        {
            yield return Line($"split a room at {area}", rooms =>
            {
                rooms.Split(area);
                return Dump(rooms);
            });
        }

        yield return Line("copy a room", static rooms =>
        {
            rooms.Level.AssignRoomToFree(RoomCopy.Create(rooms.Middle, rooms.Level));
            return Dump(rooms);
        });

        yield return Line("copy a room with all that flip rooms have", static rooms =>
        {
            rooms.Level.AssignRoomToFree(RoomCopy.Create(rooms.Middle, rooms.Level, static instance => instance.CopyToAlternateRooms, fullCopy: true));
            return Dump(rooms);
        });

        yield return Line("copy a room without its objects", static rooms =>
        {
            rooms.Level.AssignRoomToFree(RoomCopy.Create(rooms.Middle, rooms.Level, null));
            return Dump(rooms);
        });
    }

    private static IEnumerable<string> PortalEdits()
    {
        foreach (RectangleInt2 area in new RectangleInt2[] { new(1, 1, Last, Last), new(-2, 0, Last, 3), new(0, 0, 3, Last) })
        {
            yield return Line($"resize a room to {area} and repair the portals around it", rooms =>
            {
                HashSet<Room> changed = [];

                foreach (Room version in rooms.Middle.Versions)
                {
                    foreach (PortalInstance portal in version.Portals)
                        changed.Add(portal.AdjoiningRoom);

                    RoomArea.Resize(version, rooms.Level, area, useFloor: true);
                }

                NeighborPortals.Fixup(rooms.Level, [rooms.AnyMiddle], [rooms.AnyMiddle], ref changed);

                return [Names(changed), .. Dump(rooms)];
            });
        }

        foreach (RectangleInt2 area in new RectangleInt2[] { new(0, 0, Last, 2), new(1, 1, 3, 3) })
        {
            yield return Line($"split a room at {area} and repair the portals around it", rooms =>
            {
                HashSet<Room> changed = [.. rooms.Middle.Portals.Select(static portal => portal.AdjoiningRoom)];
                Room part = rooms.Split(area);

                NeighborPortals.Fixup(rooms.Level, [rooms.AnyMiddle, part], [rooms.AnyMiddle, part], ref changed);

                return [Names(changed), .. Dump(rooms)];
            });
        }

        yield return Line("give the rooms around a room the portals that they lost", static rooms =>
        {
            foreach (Room room in rooms.Level.ExistingRooms.Except(rooms.Middle.Versions))
            {
                foreach (PortalInstance portal in room.Portals)
                    room.RemoveObjectAndSingularPortal(rooms.Level, portal);
            }

            HashSet<Room> changed = [];
            NeighborPortals.Fixup(rooms.Level, [rooms.AnyMiddle], [rooms.AnyMiddle], ref changed);

            return [Names(changed), .. Dump(rooms)];
        });

        foreach (bool isAllowed in new[] { true, false })
        {
            yield return Line($"take away the portals to other rooms{(isAllowed ? string.Empty : ", which is refused")}", rooms =>
            {
                int asked = 0;
                bool isDone = NeighborPortals.RemoveOutside(rooms.Level, rooms.Middle.Versions.Append(rooms.Below), portals =>
                {
                    asked += portals.Count;
                    return isAllowed;
                });

                return [$"{isDone} {asked}", .. Dump(rooms)];
            });
        }

        yield return Line("take away the portals to other rooms of all rooms", static rooms =>
            [NeighborPortals.RemoveOutside(rooms.Level, rooms.Level.ExistingRooms, static _ => throw new InvalidOperationException("No portal leads out.")).ToString(), .. Dump(rooms)]);
    }

    private static string Line(string name, Func<Rooms, IEnumerable<string>> describe)
        => $"{name}: {TextChecksum.OfLines(ForRooms(describe))}";

    private static IEnumerable<string> ForRooms(Func<Rooms, IEnumerable<string>> describe, TRVersion.Game game = TRVersion.Game.TombEngine, int seeds = Seeds)
        => Enumerable.Range(0, seeds).SelectMany(seed => describe(new Rooms(seed, game)));

    private static IEnumerable<string> Dump(Rooms rooms)
    {
        foreach (Room room in rooms.Level.ExistingRooms)
            room.Rebuild(relight: false);

        return [LevelTextDump.Create(rooms.Level)];
    }

    private static IEnumerable<VectorInt2> All(Room room)
        => from x in Enumerable.Range(0, room.NumXSectors) from z in Enumerable.Range(0, room.NumZSectors) select new VectorInt2(x, z);

    private static IEnumerable<VectorInt2> Inside(Room room)
        => All(room).Where(position => room.GetSector(position).Type != SectorType.BorderWall);

    private static string Names(IEnumerable<Room> rooms)
        => string.Join(", ", rooms.Select(static room => room.Name).Order(StringComparer.Ordinal));

    private static string Text(RoomConnectionInfo connection)
        => $"{connection.AnyType} {connection.VisualType} {connection.TraversableType} {connection.IsTriangularPortal} {connection.Portal?.Direction}";

    // A room in the middle with a neighbor on the side of the higher X, one above and one below. By the seed the middle room and the rooms around it have flip rooms, of one group or of two.
    private sealed class Rooms
    {
        private readonly Random _random;
        private readonly RandomRooms _shapes;
        private readonly bool _isFlipRoomFirst;

        public Rooms(int seed, TRVersion.Game game)
        {
            _random = new Random(seed);
            _shapes = new RandomRooms(seed, maxSplits: 2);
            _isFlipRoomFirst = seed % 4 > 1;

            var builder = new LevelBuilder(game);
            Level = builder.Level;
            DefaultPathSeparators.Pin(Level.Settings, '/');

            Middle = Create("Middle", x: 10, height: 0);
            Beside = Create("Beside", x: 10 + Size - 2, height: _random.Next(-2, 3) * Click);
            Above = Create("Above", x: 10, height: StoreyHeight);
            Below = Create("Below", x: 10, height: -StoreyHeight);

            var floorPortal = new RectangleInt2(1, 1, 3, 2);
            var ceilingPortal = new RectangleInt2(2, 1, 3, 3);

            if (seed % 3 > 0)
                AddFlipRoom(builder, Middle, group: 1);

            if (seed % 3 > 1)
            {
                AddFlipRoom(builder, Below, group: (short)(1 + seed % 2));
                AddFlipRoom(builder, Beside, group: (short)(2 - seed % 2));
            }

            foreach (Room middle in Middle.Versions)
            {
                foreach (Room below in Below.Versions)
                    Join(below, middle, floorPortal);

                Join(middle, Above, ceilingPortal);
            }

            AddPortal(new RectangleInt2(Last, 1, Last, 3 - seed % 2), PortalDirection.WallPositiveX, Beside);
            AddPortal(floorPortal, PortalDirection.Floor, Below);
            AddPortal(ceilingPortal, PortalDirection.Ceiling, Above);
            AddObjects();

            if (seed % 8 == 7)
                Middle.Properties.Type = RoomType.Water;
        }

        public Level Level { get; }

        public Room Middle { get; }

        public Room Beside { get; }

        public Room Above { get; }

        public Room Below { get; }

        // One of the two versions of the middle room, which stands for both of them.
        public Room AnyMiddle => _isFlipRoomFirst ? Middle.Versions.Last() : Middle;

        // Splits the middle room and its flip room in the same way, in either order.
        public Room Split(RectangleInt2 area)
        {
            Room first = AnyMiddle;
            Room? second = first.AlternateOpposite;

            Room part = RoomSplit.Split(first, Level, area);
            Level.AssignRoomToFree(part);

            if (second is not null)
                Level.AssignRoomToFree(RoomSplit.Split(second, Level, area, part));

            return part;
        }

        private Room Create(string name, int x, int height)
        {
            Room room = _shapes.Create(Level, x, 10);
            room.Position += new VectorInt3(0, height, 0);
            room.Name = name;

            return room;
        }

        // Some sectors of the flip room have a shape of their own.
        private void AddFlipRoom(LevelBuilder builder, Room room, short group)
        {
            Room flipRoom = builder.AddFlipRoom(room, group).Room;

            foreach (Sector sector in flipRoom.Sectors)
            {
                if (_random.Next(4) == 0)
                    _shapes.Shape(sector);
            }
        }

        // Brings most ceilings of a room to the floors above them, some of them but for a corner, so that their portal is open there.
        private void Join(Room below, Room above, RectangleInt2 area)
        {
            for (int x = area.X0; x <= area.X1; x++)
            {
                for (int z = area.Y0; z <= area.Y1; z++)
                {
                    if (_random.Next(5) == 0)
                        continue;

                    ref SectorSurface ceiling = ref below.Sectors[x, z].Ceiling;
                    ceiling = above.Sectors[x, z].Floor;
                    ceiling.Offset(above.Position.Y - below.Position.Y);

                    if (_random.Next(4) == 0)
                    {
                        var corner = (SectorEdge)_random.Next((int)SectorEdge.Count);
                        ceiling.SetHeight(corner, ceiling.GetHeight(corner) + Click);
                    }

                    if (_random.Next(8) == 0)
                        above.Sectors[x, z].ForceFloorSolid = true;
                }
            }
        }

        private void AddPortal(RectangleInt2 area, PortalDirection direction, Room neighbor)
        {
            foreach (ObjectInstance portal in Middle.AddObject(Level, new PortalInstance(area, direction, neighbor)))
                ((PortalInstance)portal).Opacity = (PortalOpacity)_random.Next(3);
        }

        private void AddObjects()
        {
            for (uint i = 0; i < 4; i++)
            {
                Middle.AddObject(Level, new StaticInstance { WadObjectId = new WadStaticId(i), Position = RandomPosition(), RotationY = 30.0f });
                Middle.AddObject(Level, new MoveableInstance { WadObjectId = new WadMoveableId(100 + i), Position = RandomPosition() });
            }

            Middle.AddObject(Level, new LightInstance(LightType.Point) { Position = RandomPosition() });
            Middle.AddObject(Level, new CameraInstance { Position = RandomPosition() });
            Middle.AddObject(Level, new TriggerInstance(new RectangleInt2(1, 1, 2, 3)) { TriggerType = TriggerType.Pad, TargetType = TriggerTargetType.FlipMap, Target = new TriggerParameterUshort(1), Timer = new TriggerParameterUshort(0) });
            Middle.AddObject(Level, new TriggerInstance(new RectangleInt2(3, 2, 3, 2)) { TargetType = TriggerTargetType.Object, Target = Middle.Objects[1] });

            foreach (Room room in Level.ExistingRooms)
            {
                for (int x = 1; x < Last; x++)
                {
                    for (int z = 1; z < Last; z++)
                    {
                        if (_random.Next(4) == 0)
                            room.AddObject(Level, new GhostBlockInstance { SectorPosition = new VectorInt2(x, z), Floor = RandomOffsets(), Ceiling = RandomOffsets() });
                    }
                }
            }
        }

        private Vector3 RandomPosition()
            => new(Middle.NumXSectors * Level.SectorSizeUnit * _random.NextSingle(), _random.Next(10) * Click, Middle.NumZSectors * Level.SectorSizeUnit * _random.NextSingle());

        private SectorSurface RandomOffsets()
            => new() { XnZp = _random.Next(-1, 2) * Click, XpZp = _random.Next(-1, 2) * Click, XpZn = _random.Next(-1, 2) * Click, XnZn = _random.Next(-1, 2) * Click };
    }
}
