#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Pathfinding;

/// <summary>
/// Builds the enemy pathfinding data of a level: boxes (rectangles of sectors with one floor height), the overlaps that link them, and the zones of
/// every kind of enemy. The code is shared by the engines; where they differ, it asks <see cref="PathfindingRules"/>.
/// </summary>
/// <remarks>
/// The algorithm was decompiled from the original level tools, which kept the state of a floor probe in globals: the room being probed, whether a
/// sector with the box flag was met, whether the floor still counts as under water, the monkey swing of the last sector read and whether a wall portal
/// was crossed. The probing functions set and read that state across calls (a jump test sees what the previous probe left), and the output depends on
/// it, so it stays shared state of the generator here, in the same order of calls.
/// </remarks>
public sealed class PathfindingGenerator
{
    private readonly PathfindingRules _rules;
    private readonly IProgressReporter _reporter;
    private readonly List<PathfindingBox> _boxes = [];
    private readonly Dictionary<BoxKey, int> _boxIndexes = [];
    private readonly List<PathfindingOverlap> _overlaps = [];

    // The boxes that a search for the reachable ones has found.
    private bool[] _found = [];

    // The state of a floor probe.
    private Room _room;
    private bool _flipped;
    private bool _blockable;
    private bool _underwater = true;
    private bool _shallow;
    private bool _monkey;
    private bool _crossedWallPortal;
    private bool _jump;

    // A probe that goes through more portals than there are rooms came back to a room and would never end, because the sector that it looks for stays the same.
    private readonly int _roomCount;
    private bool _reportedLoop;
    private readonly HashSet<PathfindingPortalLoop> _portalLoops = [];

    private readonly CancellationToken _cancellationToken;

    private PathfindingGenerator(PathfindingRules rules, IProgressReporter reporter, Room firstRoom, int roomCount, CancellationToken cancellationToken)
    {
        _rules = rules;
        _reporter = reporter;
        _room = firstRoom;
        _roomCount = roomCount;
        _cancellationToken = cancellationToken;
    }

    /// <summary>Builds the pathfinding data of a set of rooms.</summary>
    /// <param name="rooms">The rooms in the order the engine numbers them; empty slots are <see langword="null"/>. The order decides the box numbers.</param>
    /// <param name="rules">The rules of the engine.</param>
    /// <param name="reporter">Gets the warnings about portals the generator cannot follow.</param>
    /// <param name="cancellationToken">Ends the build early.</param>
    /// <returns>
    /// The data. When the boxes reach the box limit, the data has the boxes found so far and no overlaps; when the overlaps reach the overlap limit, it
    /// has the overlaps found so far, and the list of the last box has no end.
    /// </returns>
    /// <exception cref="OperationCanceledException">The build was ended early.</exception>
    public static PathfindingData Generate(IReadOnlyList<Room?> rooms, PathfindingRules rules, IProgressReporter reporter, CancellationToken cancellationToken = default)
    {
        var sectorBoxes = new Dictionary<Room, int[,]>(ReferenceEqualityComparer.Instance);
        Room? firstRoom = null;

        foreach (Room? room in rooms)
        {
            if (room is null)
                continue;

            var boxes = new int[room.NumXSectors, room.NumZSectors];

            for (int x = 0; x < room.NumXSectors; x++)
            {
                for (int z = 0; z < room.NumZSectors; z++)
                    boxes[x, z] = PathfindingData.NoBox;
            }

            sectorBoxes.Add(room, boxes);
            firstRoom ??= room;
        }

        if (firstRoom is null)
            return new PathfindingData([], [], NewZones(rules, 0), sectorBoxes);

        var generator = new PathfindingGenerator(rules, reporter, firstRoom, sectorBoxes.Count, cancellationToken);

        if (generator.BuildBoxes(rooms, sectorBoxes))
            generator.BuildOverlaps();

        return new PathfindingData(generator._boxes, generator._overlaps, generator.BuildZones(), sectorBoxes) { PortalLoops = [.. generator._portalLoops] };
    }

    // Goes through the sectors of the rooms that exist while the flip maps are off, then through the flip rooms, and gives each sector the box that
    // starts from it. Stops when the box limit is reached.
    private bool BuildBoxes(IReadOnlyList<Room?> rooms, Dictionary<Room, int[,]> sectorBoxes)
    {
        for (int pass = 0; pass < 2; pass++)
        {
            bool flipRooms = pass == 1;

            foreach (Room? room in rooms)
            {
                if (room is null || (room.AlternateBaseRoom is not null) != flipRooms)
                    continue;

                int[,] boxes = sectorBoxes[room];

                for (int z = 0; z < room.NumZSectors; z++)
                {
                    _cancellationToken.ThrowIfCancellationRequested();

                    for (int x = 0; x < room.NumXSectors; x++)
                    {
                        int boxIndex = PathfindingData.NoBox;

                        if (!room.Properties.FlagExcludeFromPathFinding && x != 0 && z != 0 && x != room.NumXSectors - 1 && z != room.NumZSectors - 1
                            && GetBox(x, z, room) is PathfindingBox box)
                        {
                            boxIndex = AddBox(box);

                            if (boxIndex < 0)
                                return false;
                        }

                        boxes[x, z] = boxIndex;
                    }
                }
            }

            // The original tools swapped every room with its flip room here; the probe takes the flip room where it matters instead.
            _flipped = true;
        }

        _flipped = false;
        return true;
    }

    // Adds a box, or returns the box with the same bounds and height that exists already and takes over what the new one adds to it.
    private int AddBox(PathfindingBox box)
    {
        if (_boxes.Count >= _rules.BoxLimit)
            return -1;

        var key = new BoxKey(box.Xmin, box.Xmax, box.Zmin, box.Zmax, box.Height, _rules.DuplicateBoxesMatchWater && box.Water);

        if (_boxIndexes.TryGetValue(key, out int index))
        {
            PathfindingBox existing = _boxes[index];

            // The room of a box in water decides its water flag when the zones are built.
            if (box.Water || box.Shallow)
                existing.Room = box.Room;

            existing.Flipped |= box.Flipped;
            existing.Water |= box.Water;
            existing.Shallow |= box.Shallow;
            return index;
        }

        _boxIndexes.Add(key, _boxes.Count);
        _boxes.Add(box);
        return _boxes.Count - 1;
    }

    // Makes the box that starts from a sector: a single sector when the sector has the box flag, otherwise the sector grown in all four directions
    // for as long as the floor height and the monkey swing stay the same.
    private PathfindingBox? GetBox(int x, int z, Room startRoom)
    {
        Sector sector = startRoom.Sectors[x, z];

        if ((sector.Flags & SectorFlags.NotWalkableFloor) != 0)
            return null;

        if (sector.HasCollisionWall
            || sector.WallPortal is not null && sector.WallPortal.Opacity == PortalOpacity.SolidFaces)
            return null;

        int currentX = startRoom.Position.X + x;
        int currentZ = startRoom.Position.Z + z;

        _room = startRoom;
        ClampRoom(currentX, currentZ);

        _blockable = false;
        _underwater = true;
        _shallow = false;
        _monkey = false;

        int floor = GetHeight(currentX, currentZ, out bool slope);

        if (floor == _rules.NoHeight)
            return null;

        Room waterRoom = _rules.BoxWaterFromStartRoom ? startRoom : _room;
        var box = new PathfindingBox(_room, floor)
        {
            Slope = slope,
            Water = waterRoom.Properties.Type == RoomType.Water && _underwater,
            Shallow = _shallow,
            Monkey = _monkey,
            Unflipped = !_flipped,
            Flipped = _flipped
        };

        if (_blockable)
        {
            box.Xmin = currentX;
            box.Zmin = currentZ;
            box.Xmax = currentX + 1;
            box.Zmax = currentZ + 1;
            box.Blockable = true;
            return box;
        }

        // A second sector with the box flag ends the box from here on.
        _blockable = true;
        Grow(box, currentX, currentZ, startRoom);
        return box;
    }

    // Grows a box from its first sector: each round tries to move the edge toward negative Z, then positive X, then positive Z, then negative X by one
    // row, and an edge that fails once stays where it is. A row joins when every sector along the edge and every sector of the row has the floor height
    // of the box and the monkey swing of its first sector; a row behind a wall portal joins only when neither room has a flip room.
    private void Grow(PathfindingBox box, int startX, int startZ, Room startRoom)
    {
        const int GrowXmin = 0x01;
        const int GrowXmax = 0x02;
        const int GrowZmin = 0x04;
        const int GrowZmax = 0x08;

        int floor = box.Height;
        bool monkey = box.Monkey;
        int direction = GrowXmin | GrowXmax | GrowZmin | GrowZmax;
        int xMin = startX;
        int xMax = startX;
        int zMin = startZ;
        int zMax = startZ;

        // The room each edge starts its walk in: the room of the first sector of that edge in the last round.
        Room zMinRoom = startRoom;
        Room xMaxRoom = startRoom;
        Room zMaxRoom = startRoom;
        Room xMinRoom = startRoom;

        while (direction != 0)
        {
            if ((direction & GrowZmin) != 0)
            {
                if (GrowEdge(ref zMinRoom, floor, monkey, xMin, xMax, alongX: true, row: zMin, beyond: zMin - 1))
                    zMin--;
                else
                    direction &= ~GrowZmin;
            }

            if ((direction & GrowXmax) != 0)
            {
                if (GrowEdge(ref xMaxRoom, floor, monkey, zMin, zMax, alongX: false, row: xMax, beyond: xMax + 1))
                    xMax++;
                else
                    direction &= ~GrowXmax;
            }

            if ((direction & GrowZmax) != 0)
            {
                if (GrowEdge(ref zMaxRoom, floor, monkey, xMax, xMin, alongX: true, row: zMax, beyond: zMax + 1))
                    zMax++;
                else
                    direction &= ~GrowZmax;
            }

            if ((direction & GrowXmin) != 0)
            {
                if (GrowEdge(ref xMinRoom, floor, monkey, zMax, zMin, alongX: false, row: xMin, beyond: xMin - 1))
                    xMin--;
                else
                    direction &= ~GrowXmin;
            }
        }

        box.Xmin = xMin;
        box.Zmin = zMin;
        box.Xmax = xMax + 1;
        box.Zmax = zMax + 1;
    }

    // Walks one edge of a growing box from one end to the other and tells whether the row beyond it can join the box. The edge is the outer row of the
    // box (at Z = row when it runs along X, at X = row when it runs along Z) and the walk goes from first to last. It starts in the room that the walk
    // of this edge started in the round before, and updates it.
    private bool GrowEdge(ref Room edgeRoom, int floor, bool monkey, int first, int last, bool alongX, int row, int beyond)
    {
        int step = last >= first ? 1 : -1;
        Room walkRoom = edgeRoom;

        _crossedWallPortal = false;
        _room = edgeRoom;

        for (int position = first; ; position += step)
        {
            if (floor != Height(position, row) || floor != Height(position, beyond) || _monkey != monkey)
                return false;

            if (position == first)
                edgeRoom = _room;

            if (_crossedWallPortal)
            {
                // A box goes on into another room only when neither room has a flip room.
                if (_room != walkRoom && (_room.Alternated || walkRoom.Alternated))
                    return false;

                _room = walkRoom;

                if (floor != Height(position, beyond))
                    return false;

                _crossedWallPortal = false;
            }

            if (position == last)
                return true;
        }

        int Height(int position, int across)
            => alongX ? GetHeight(position, across) : GetHeight(across, position);
    }

    // Gets the version of a room that is in the game in the state of the probe. Portals always name the base room, and so does a box that is the same in
    // both states. The zones know two states only, so the flip map numbers do not matter.
    private Room InState(Room room)
        => _flipped && room.AlternateRoom is { } flipRoom ? flipRoom : room;

    // Finds the room a world sector is in, starting from the room of the probe: a sector outside the probe room is looked for through the wall portals
    // on its border, and then the probe goes down through floor portals that do not change between water and dry. Returns whether the sector can be
    // reached.
    private bool ClampRoom(int x, int z)
    {
        bool clamped = NeedsClamping(x, z);

        if (!clamped && _rules.ResolvesSectorOnlyAfterClamping)
            return true;

        Room room = _room;
        Room? lastRoom = null;
        int localX;
        int localZ;
        Sector sector;
        int followed = 0;

        while (NeedsClamping(x, z))
        {
            localX = Math.Clamp(x - room.Position.X, 0, room.NumXSectors - 1);
            localZ = Math.Clamp(z - room.Position.Z, 0, room.NumZSectors - 1);
            sector = room.Sectors[localX, localZ];

            // The original tools could not go on from a corner of a room, where three rooms meet: such a sector counts as out of reach.
            if ((localX == 0 || localX == room.NumXSectors - 1) && (localZ == 0 || localZ == room.NumZSectors - 1))
                return false;

            if (sector.WallPortal is null)
                break;

            Room adjoiningRoom = InState(sector.WallPortal.AdjoiningRoom);

            if (_rules.StopsAtPortalLoops)
            {
                if (adjoiningRoom == lastRoom)
                {
                    _reporter.ReportWarn("Recursive portal setup found in room " + room + " at sector (" + localX + "," + localZ + "). Remove invalid portal.");
                    _portalLoops.Add(new PathfindingPortalLoop(room, new VectorInt2(localX, localZ)));
                    return false;
                }

                lastRoom = room;
            }

            if (++followed > _roomCount)
                return EndLoop(room);

            _room = adjoiningRoom;
            room = adjoiningRoom;

            if (sector.WallPortal.Opacity == PortalOpacity.SolidFaces)
                return false;
        }

        room = _room;
        localX = x - room.Position.X;
        localZ = z - room.Position.Z;

        if (localX < 0 || localZ < 0 || localX >= room.NumXSectors || localZ >= room.NumZSectors)
            return false;

        sector = room.Sectors[localX, localZ];

        while (PortalConnections.OfFloor(room, new VectorInt2(localX, localZ), true).TraversableType == RoomConnectionType.FullPortal)
        {
            Room adjoiningRoom = InState(sector.FloorPortal.AdjoiningRoom);

            if (room.Properties.Type == RoomType.Water != (adjoiningRoom.Properties.Type == RoomType.Water))
                break;

            // The wall portals before counted too.
            if (++followed > 2 * _roomCount)
                return EndLoop(room);

            _room = adjoiningRoom;
            room = adjoiningRoom;
            localX = x - room.Position.X;
            localZ = z - room.Position.Z;
            sector = room.Sectors[localX, localZ];
        }

        return true;
    }

    // Ends a probe that goes round in portals, which only a broken level has: the sector counts as out of reach. One such place is met by many probes, so only the first is told.
    private bool EndLoop(Room room)
    {
        if (!_reportedLoop)
        {
            _reporter.ReportWarn("Portals that lead back to room " + room + " found while building the pathfinding data. Remove the invalid portals.");
            _portalLoops.Add(new PathfindingPortalLoop(room, null));
        }

        _reportedLoop = true;
        return false;
    }

    // The test of the original tools compares world sector coordinates with the size of the room.
    private bool NeedsClamping(int x, int z)
        => x < 0 || z < 0 || x > _room.NumXSectors - 1 || z > _room.NumZSectors - 1;

    private int GetHeight(int x, int z)
        => GetHeight(x, z, out _);

    // Reads the floor of a world sector from the room of the probe: through a wall portal on it, then down through the floor portals. Returns the
    // floor height in the unit of the engine, or NoHeight when enemies cannot stand there. Updates the probe state: the room (back to the room of the
    // sector before the floor portals), the box flag, whether the floor is still under water and the monkey swing.
    private int GetHeight(int x, int z, out bool slope)
    {
        slope = false;

        if (!FindFloor(x, z, out Room sectorRoom, out Room room, out Sector? sector))
            return _rules.NoHeight;

        // Enemies stand on the floor of the collision, which a ghost block moves.
        SectorSurface surface = sector.GetCollisionSurface(floor: true);
        int xnZp = _rules.Height(surface.XnZp);
        int xpZp = _rules.Height(surface.XpZp);
        int xpZn = _rules.Height(surface.XpZn);
        int xnZn = _rules.Height(surface.XnZn);

        int average = _rules.Average(xnZp + xpZp + xpZn + xnZn);
        int floor = average + _rules.Height(room.Position.Y);
        bool waterRoom = room.Properties.Type == RoomType.Water;

        if (_underwater && waterRoom && sector.CeilingPortal is not null && _rules.SurfaceOver(Ceiling(room, sector), average, floor) is WaterSurface waterSurface)
        {
            Room roomAbove = InState(sector.CeilingPortal.AdjoiningRoom);

            if (roomAbove.Properties.Type != RoomType.Water)
            {
                _underwater = waterSurface.Underwater;
                _shallow |= waterSurface.Shallow;
            }
        }

        _room = sectorRoom;

        if (IsSteep(xnZp, xpZp, xpZn, xnZn))
        {
            switch (_rules.OnSteepFloor(_underwater, waterRoom))
            {
                case SteepFloor.Slope:
                    slope = true;
                    break;

                case SteepFloor.NoFloor:
                    return _rules.NoHeight;
            }
        }

        if ((sector.Flags & SectorFlags.Box) != 0)
        {
            if (_blockable)
                return _rules.NoHeight;

            _blockable = true;
        }

        _monkey = _rules.SupportsMonkeySwings && (sector.Flags & SectorFlags.Monkey) != 0;
        return floor;

        int Ceiling(Room room, Sector sector)
            => _rules.Height(sector.GetCollisionSurface(floor: false).Max) + _rules.Height(room.Position.Y);
    }

    // Finds the sector whose floor enemies stand on at a world sector: the sector in the room of the probe, or behind the wall portal on it (which
    // moves the probe to that room), and then down through the open floor portals and the solid ones between water and a dry room (which move the
    // probe too). Returns false for a wall, a sector enemies may not walk on, or a sector out of the room.
    private bool FindFloor(int x, int z, out Room sectorRoom, out Room floorRoom, [NotNullWhen(true)] out Sector? sector)
    {
        Room room = _room;

        sectorRoom = room;
        floorRoom = room;
        sector = null;

        if (room.Properties.FlagExcludeFromPathFinding)
            return false;

        int localX = x - room.Position.X;
        int localZ = z - room.Position.Z;

        if (localX < 0 || localX > room.NumXSectors - 1 || localZ < 0 || localZ > room.NumZSectors - 1)
            return false;

        sector = room.Sectors[localX, localZ];

        if (sector.HasCollisionWall
            && (sector.WallPortal is null || sector.WallPortal.Opacity == PortalOpacity.SolidFaces)
            || (sector.Flags & SectorFlags.NotWalkableFloor) != 0)
        {
            return false;
        }

        if (sector.WallPortal is not null && sector.WallPortal.Opacity != PortalOpacity.SolidFaces)
        {
            room = InState(sector.WallPortal.AdjoiningRoom);
            _room = room;
            _crossedWallPortal = true;

            localX = x - room.Position.X;
            localZ = z - room.Position.Z;

            // A portal of a broken level can name a room that is somewhere else.
            if (localX < 0 || localX > room.NumXSectors - 1 || localZ < 0 || localZ > room.NumZSectors - 1)
                return false;

            sector = room.Sectors[localX, localZ];
        }

        sectorRoom = room;
        int followed = 0;

        // The portals are those of the collision: a ghost block can close one, and enemies then stand on it as Lara does.
        var connection = PortalConnections.OfFloor(room, new VectorInt2(localX, localZ), true);

        while (sector.FloorPortal is not null && connection.TraversableType != RoomConnectionType.NoPortal)
        {
            Room roomBelow = InState(sector.FloorPortal.AdjoiningRoom);

            // A solid floor portal is a floor, unless it is the surface between water and a dry room.
            bool sameWater = room.Properties.Type == RoomType.Water == (roomBelow.Properties.Type == RoomType.Water);

            if (sector.FloorPortal.Opacity == PortalOpacity.SolidFaces && sameWater)
                break;

            if (++followed > _roomCount)
                return EndLoop(room);

            _room = roomBelow;
            room = roomBelow;
            localX = x - room.Position.X;
            localZ = z - room.Position.Z;
            sector = room.Sectors[localX, localZ];
            connection = PortalConnections.OfFloor(room, new VectorInt2(localX, localZ), true);
        }

        floorRoom = room;
        return (sector.Flags & SectorFlags.NotWalkableFloor) == 0;
    }

    // Whether a floor is too steep to walk on: three of its edges rise by three clicks or more, two opposite edges do, or two edges that meet at an end
    // of the diagonal the floor is split along do.
    private bool IsSteep(int xnZp, int xpZp, int xpZn, int xnZn)
    {
        int steep = _rules.Clicks(3);
        int positiveZ = Math.Abs(xnZp - xpZp) >= steep ? 1 : 0;
        int positiveX = Math.Abs(xpZp - xpZn) >= steep ? 1 : 0;
        int negativeZ = Math.Abs(xpZn - xnZn) >= steep ? 1 : 0;
        int negativeX = Math.Abs(xnZn - xnZp) >= steep ? 1 : 0;

        // The diagonal the floor is split along: the one between two equal corners, otherwise the one whose corners are not the highest or lowest.
        bool splitAlongXpZpToXnZn;

        if (xnZp == xpZn)
            splitAlongXpZpToXnZn = false;
        else if (xpZp == xnZn)
            splitAlongXpZpToXnZn = true;
        else
            splitAlongXpZpToXnZn = xnZp < xpZp && xnZp < xnZn || xpZn < xpZp && xpZn < xnZn || xnZp > xpZp && xnZp > xnZn || xpZn > xpZp && xpZn > xnZn;

        if (positiveZ + positiveX + negativeZ + negativeX >= 3 || positiveZ + negativeZ == 2 || positiveX + negativeX == 2)
            return true;

        return splitAlongXpZpToXnZn
            ? positiveZ + positiveX == 2 || negativeZ + negativeX == 2
            : positiveZ + negativeX == 2 || positiveX + negativeZ == 2;
    }

    // Links every pair of boxes that an enemy can move between. Boxes of rooms without a flip room exist in both flip states; the boxes of a flip pair
    // exist in one. The overlaps of a box are checked in the state without flips first, then in the flipped state for the pairs not checked yet.
    private void BuildOverlaps()
    {
        if (_boxes.Count == 0)
            return;

        foreach (PathfindingBox box in _boxes)
        {
            if (!box.Room.Alternated)
            {
                box.Unflipped = true;
                box.Flipped = true;
            }
        }

        var grid = new PathfindingBoxGrid(_boxes);

        for (int i = 0; i < _boxes.Count; i++)
        {
            PathfindingBox box = _boxes[i];
            int count = _overlaps.Count;
            IReadOnlyList<int> near = grid.GetNear(box);

            _cancellationToken.ThrowIfCancellationRequested();
            box.OverlapIndex = PathfindingBox.NoOverlaps;

            if (box.Unflipped)
            {
                _flipped = false;

                foreach (int j in near)
                {
                    if (i != j && _boxes[j].Unflipped && CheckOverlap(box, _boxes[j]) && !AddOverlap(i, j))
                        return;
                }
            }

            if (box.Flipped)
            {
                _flipped = true;

                foreach (int j in near)
                {
                    PathfindingBox other = _boxes[j];

                    if (i != j && other.Flipped && !(box.Unflipped && other.Unflipped) && CheckOverlap(box, other) && !AddOverlap(i, j))
                        return;
                }
            }

            if (_overlaps.Count != count)
                _overlaps[^1] = _overlaps[^1] with { End = true };
        }

        _flipped = false;
    }

    // Adds an overlap from one box to another with the jump and monkey swing that the overlap test found. Returns false when the overlap limit is
    // reached, which ends the overlaps.
    private bool AddOverlap(int from, int to)
    {
        if (_overlaps.Count >= _rules.OverlapLimit)
            return false;

        if (_boxes[from].OverlapIndex == PathfindingBox.NoOverlaps)
            _boxes[from].OverlapIndex = _overlaps.Count;

        _overlaps.Add(new PathfindingOverlap(from, to, _jump, _monkey, End: false));
        return true;
    }

    // Tests whether an enemy can move between two boxes: boxes that overlap on both axes with the same floor, boxes that share an edge where every
    // sector beyond the edge of the higher box has the floor of the lower one, or boxes with the same floor on either side of a narrow gap.
    private bool CheckOverlap(PathfindingBox a, PathfindingBox b)
    {
        _jump = false;
        _monkey = false;

        (PathfindingBox high, PathfindingBox low) = b.Height > a.Height ? (b, a) : (a, b);
        bool overlapsOnX = high.Xmax > low.Xmin && high.Xmin < low.Xmax;
        bool overlapsOnZ = high.Zmax > low.Zmin && high.Zmin < low.Zmax;

        if (!overlapsOnX)
        {
            if (overlapsOnZ && TestJump(high, low, gapOnX: true))
            {
                _jump = true;
                return true;
            }

            if (!overlapsOnZ)
                return false;

            if (high.Xmax == low.Xmin)
            {
                if (!TestEdge(high, low, edgeOnX: true, maxEdge: true))
                    return false;
            }
            else if (high.Xmin == low.Xmax)
            {
                if (!TestEdge(high, low, edgeOnX: true, maxEdge: false))
                    return false;
            }
            else
            {
                return false;
            }
        }
        else if (overlapsOnZ)
        {
            if (high.Height != low.Height)
                return false;
        }
        else
        {
            if (TestJump(low, high, gapOnX: false))
            {
                _jump = true;
                return true;
            }

            if (high.Zmax == low.Zmin)
            {
                if (!TestEdge(high, low, edgeOnX: false, maxEdge: true))
                    return false;
            }
            else if (high.Zmin == low.Zmax)
            {
                if (!TestEdge(high, low, edgeOnX: false, maxEdge: false))
                    return false;
            }
            else
            {
                return false;
            }
        }

        if (high.Monkey && low.Monkey)
            _monkey = true;

        return true;
    }

    // Tests the shared edge of two boxes: every sector of the higher box along the edge can be reached, and the sector beyond it has the floor of the
    // lower box. The edge is the maximum or minimum one of the higher box, on X or on Z.
    private bool TestEdge(PathfindingBox high, PathfindingBox low, bool edgeOnX, bool maxEdge)
    {
        int start = edgeOnX ? Math.Max(high.Zmin, low.Zmin) : Math.Max(high.Xmin, low.Xmin);
        int end = edgeOnX ? Math.Min(high.Zmax, low.Zmax) : Math.Min(high.Xmax, low.Xmax);
        int edge = edgeOnX ? (maxEdge ? high.Xmax : high.Xmin) : (maxEdge ? high.Zmax : high.Zmin);
        int inside = maxEdge ? edge - 1 : edge;
        int outside = maxEdge ? edge : edge - 1;

        for (int position = start; position < end; position++)
        {
            _room = InState(high.Room);

            if (!(edgeOnX ? ClampRoom(inside, position) : ClampRoom(position, inside)))
                return false;

            _blockable = false;

            if (low.Height != (edgeOnX ? GetHeight(outside, position) : GetHeight(position, outside)))
                return false;
        }

        return true;
    }

    // Tests a jump between two boxes with the same floor over a gap of one or two sectors along X or Z, in the middle of the part of the other axis
    // they share: every sector of the gap is at least two clicks lower than the boxes. The gap is either before the first box (past the far edge of the
    // second box) or past the far edge of the first box.
    private bool TestJump(PathfindingBox first, PathfindingBox second, bool gapOnX)
    {
        if (!_rules.SupportsJumps || first.Height != second.Height)
            return false;

        int across = gapOnX
            ? (Math.Max(first.Zmin, second.Zmin) + Math.Min(first.Zmax, second.Zmax)) >> 1
            : (Math.Max(first.Xmin, second.Xmin) + Math.Min(first.Xmax, second.Xmax)) >> 1;
        int firstMin = gapOnX ? first.Xmin : first.Zmin;
        int firstMax = gapOnX ? first.Xmax : first.Zmax;
        int secondMin = gapOnX ? second.Xmin : second.Zmin;
        int secondMax = gapOnX ? second.Xmax : second.Zmax;

        if (secondMax == firstMin - 1 || secondMax == firstMin - 2)
            return TestGap(second.Room, secondMax, firstMin - secondMax, across, gapOnX, second.Height);

        if (firstMax == secondMin - 1 || firstMax == secondMin - 2)
            return TestGap(_rules.JumpProbeStartsBeforeGap ? first.Room : second.Room, firstMax, secondMin - firstMax, across, gapOnX, second.Height);

        return false;
    }

    // Probes a gap that starts at a row past the edge of a box: the last row of the box can be reached, and each row of the gap can be reached and is
    // at least two clicks below the floor of the boxes.
    private bool TestGap(Room room, int gap, int width, int across, bool gapOnX, int height)
    {
        _room = InState(room);

        if (!Reach(gap - 1))
            return false;

        for (int row = gap; row < gap + width; row++)
        {
            if (!Reach(row))
                return false;

            int floor = gapOnX ? GetHeight(row, across) : GetHeight(across, row);

            if (floor > height - _rules.Clicks(2) || floor == _rules.NoHeight)
                return false;
        }

        return true;

        bool Reach(int row)
            => gapOnX ? ClampRoom(row, across) : ClampRoom(across, row);
    }

    // Gives every box a zone for every kind of enemy, in the state without flips and in the flipped state: the boxes an enemy can reach from a box that
    // has no zone yet get the next zone.
    private int[][][] BuildZones()
    {
        int[][][] zones = NewZones(_rules, _boxes.Count);

        _found = new bool[_boxes.Count];

        for (int flip = 0; flip < 2; flip++)
        {
            for (int zone = 0; zone < _rules.ZoneCount; zone++)
            {
                int[] boxZones = zones[flip][zone];
                int next = 1;

                for (int i = 0; i < _boxes.Count; i++)
                {
                    if (boxZones[i] != _rules.UnassignedZone)
                        continue;

                    _cancellationToken.ThrowIfCancellationRequested();
                    boxZones[i] = next;

                    foreach (int box in GetReachableBoxes(i, zone, flipped: flip == 1))
                    {
                        if (boxZones[box] == _rules.UnassignedZone)
                            boxZones[box] = next;
                    }

                    next++;
                }
            }
        }

        return zones;
    }

    // Finds the boxes an enemy of a zone can reach from a box by following the overlaps, in the given flip state.
    private List<int> GetReachableBoxes(int start, int zone, bool flipped)
    {
        var reachable = new List<int>();
        var stack = new Stack<int>();
        PathfindingBox startBox = _boxes[start];

        Array.Clear(_found);
        stack.Push(start);

        while (stack.Count > 0)
        {
            PathfindingBox from = _boxes[stack.Pop()];

            if (from.OverlapIndex == PathfindingBox.NoOverlaps)
            {
                if (_rules.ZoneEndsAtBoxWithoutOverlaps)
                    return reachable;

                continue;
            }

            bool last = false;

            for (int i = from.OverlapIndex; i < _overlaps.Count && !last; i++)
            {
                PathfindingOverlap overlap = _overlaps[i];
                PathfindingBox to = _boxes[overlap.Box];

                last = overlap.End;

                if (!(flipped ? to.Flipped : to.Unflipped) || !_rules.CanCross(zone, startBox, from, overlap, to) || _found[overlap.Box])
                    continue;

                stack.Push(overlap.Box);
                reachable.Add(overlap.Box);
                _found[overlap.Box] = true;
            }
        }

        return reachable;
    }

    private static int[][][] NewZones(PathfindingRules rules, int boxCount)
    {
        var zones = new int[2][][];

        for (int flip = 0; flip < 2; flip++)
        {
            zones[flip] = new int[rules.ZoneCount][];

            for (int zone = 0; zone < rules.ZoneCount; zone++)
            {
                zones[flip][zone] = new int[boxCount];
                Array.Fill(zones[flip][zone], rules.UnassignedZone);
            }
        }

        return zones;
    }

    private readonly record struct BoxKey(int Xmin, int Xmax, int Zmin, int Zmax, int Height, bool Water);
}
