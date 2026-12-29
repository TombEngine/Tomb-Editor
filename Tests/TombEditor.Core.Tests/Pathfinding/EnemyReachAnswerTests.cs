using System.Numerics;
using TestSupport;
using TombEditor.Pathfinding;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.Tests.Pathfinding;

/// <summary>The answer for a selected sector is what the marked floor shows there, and the line runs where that floor ends: over pools, over flip rooms, in doorways and at half open floors.</summary>
[TestClass]
public sealed class EnemyReachAnswerTests
{
    private const int Click = Level.FullClickHeight;
    private const int RoomSize = 6;
    private const int LevelsPerVersion = 60;

    [TestInitialize]
    public void LoadCatalog()
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    public void TheAnswerForEverySectorOfRandomLevelsIsTheMarkedFloor()
    {
        foreach (TRVersion.Game version in TRVersion.AllVersions)
        {
            EnemyLimits[] enemies = [.. EngineSpec.OfOrUnknown(version).Enemies.Movements.Values.Select(static movement => movement.Limits).OfType<EnemyLimits>().Distinct()];

            if (enemies.Length == 0)
                continue;

            var asked = new Dictionary<EnemyHabitat, int>();
            int reached = 0;
            int throughOpenings = 0;

            for (int seed = 0; seed < LevelsPerVersion; seed++)
            {
                var random = new Random(seed);
                (Level level, Room[] rooms) = CreateLevel(random, version);
                PathfindingPreview preview = PathfindingPreview.Build(level);

                foreach (EnemyLimits limits in enemies)
                {
                    bool flipped = random.Next(2) == 0;
                    Room room = PathfindingPreview.RoomIn(rooms[random.Next(rooms.Length)], flipped);
                    string name = $"{version} level {seed} {limits.Habitat} {limits.Zone} flipped {flipped}";

                    if (Create(preview, limits, flipped, room, random.Next(RoomSize) + random.NextSingle(), random.Next(RoomSize) + random.NextSingle()) is not { } picture)
                        continue;

                    asked[limits.Habitat] = asked.GetValueOrDefault(limits.Habitat) + 1;
                    AssertAnswers(picture, level, name, ref reached, ref throughOpenings);
                    AssertLines(picture, name);
                }
            }

            Assert.IsTrue(asked.Values.All(static count => count > 10) && reached > 1000 && throughOpenings > 100, $"{version}: {string.Join(", ", asked)}, reached {reached}, through openings {throughOpenings}");
        }
    }

    // The scene lies high up, because the classic generator takes any pool at height zero for a shallow one.
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(4)]
    public void AHallOverAPoolIsNotReachedWhereTheWaterIs(int depth)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 10, 10, new VectorInt3(0, 20 * Click, 0));
        RoomBuilder pool = builder.AddRoom("Pool", 6, 6, new VectorInt3(2, (20 - depth) * Click, 2), ceiling: depth * Click);
        pool.Room.Properties.Type = RoomType.Water;
        hall.Portal(new RectangleInt2(3, 3, 6, 6), PortalDirection.Floor, pool.Room);

        PathfindingPreview preview = PathfindingPreview.Build(builder.Build());
        EnemyLimits climber = LimitsOf(TRVersion.Game.TR4, 41);
        EnemyLimits shark = LimitsOf(TRVersion.Game.TR4, 93);
        var hallSectors = SectorRegion.FromRectangles([new RectangleInt2(1, 1, 8, 8)]).SectorsWidened();

        EnemyReachPicture onLand = Create(preview, climber, flipped: false, hall.Room, 1, 1)!;
        Assert.AreEqual(48, onLand.Floor.SectorCount);
        Assert.AreEqual(48, onLand.Count(hall.Room, hallSectors).Reached);
        AssertLines(onLand, "The shore has a line.");

        // It is in the pool, or was put in the hall over it.
        foreach (EnemyReachPicture inWater in new[] { Create(preview, shark, flipped: false, pool.Room, 2, 2)!, Create(preview, shark, flipped: false, hall.Room, 4, 4)! })
        {
            Assert.AreEqual((16, true, false), (inWater.Floor.SectorCount, inWater.Floor.HasWater, inWater.Floor.HasDryLand));
            Assert.AreEqual(16, inWater.Count(hall.Room, hallSectors).Reached);
        }
    }

    [TestMethod]
    public void AnOpeningOverAFlipRoomIsTheFlippedFloor()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder below = builder.AddRoom("Below", 8, 8, ceiling: 8 * Click);
        RoomBuilder above = builder.AddRoom("Above", 8, 8, new VectorInt3(0, 8 * Click, 0));
        above.Portal(new RectangleInt2(1, 1, 6, 6), PortalDirection.Floor, below.Room);
        RoomBuilder flip = builder.AddFlipRoom(below.Room, 1);
        below.Floor(new RectangleInt2(3, 1, 6, 6), 3 * Click);
        flip.Floor(new RectangleInt2(1, 1, 6, 6), 0);

        PathfindingPreview preview = PathfindingPreview.Build(builder.Build());
        EnemyLimits walker = LimitsOf(TRVersion.Game.TR4, 95);

        Assert.AreEqual(new EnemyReachCount(1, 0, 0, 0), Create(preview, walker, flipped: false, below.Room, 1, 1)!.Count(above.Room, [new(5, 5)]));
        Assert.AreEqual(new EnemyReachCount(1, 0, 1, 0), Create(preview, walker, flipped: true, flip.Room, 1, 1)!.Count(above.Room, [new(5, 5)]));

        // An enemy in the air above starts on the same floor.
        Assert.AreEqual(36, Create(preview, walker, flipped: true, above.Room, 5, 5)!.Floor.SectorCount);
    }

    private static EnemyLimits LimitsOf(TRVersion.Game version, uint slot)
        => EngineSpec.OfOrUnknown(version).Enemies.Movements[slot].Limits!;

    // The picture as the service makes it for an enemy at a place in sectors, or null for one in no box.
    private static EnemyReachPicture? Create(PathfindingPreview preview, EnemyLimits limits, bool flipped, Room room, float x, float z)
    {
        SectorPlace start = EnemyStart.Of(room, new Vector3(x, 0.0f, z) * Level.SectorSizeUnit, limits, flipped);
        EnemyReachArea area = EnemyReach.FindAll(preview, limits, flipped, new EnemyPlace(start.Room, start.Sector.X, start.Sector.Y));

        if (area.From.Box == PathfindingData.NoBox)
            return null;

        var picture = new EnemyReachPicture { State = EnemyReachState.Shown, Preview = preview, Area = area, IsFlipped = flipped, Floor = EnemyReachFloorBuilder.Build(preview, area, flipped) };

        // One on the solid half of a sector stays in the room above, and the floor that is seen there is the one below, where it may not get to.
        Assert.IsTrue(start.IsOpenBelow || TilesOf(picture).ContainsKey(FloorSeenAt(room, new VectorInt2((int)x, (int)z), flipped)), "The floor of the enemy itself is marked.");
        return picture;
    }

    private static Dictionary<(Room, VectorInt2), EnemyReachTile> TilesOf(EnemyReachPicture picture)
        => picture.Floor.Rooms.SelectMany(static room => room.Tiles.Select(tile => (room.Room, Tile: tile))).ToDictionary(static entry => (entry.Room, entry.Tile.Sector), static entry => entry.Tile);

    private static void AssertAnswers(EnemyReachPicture picture, Level level, string name, ref int reached, ref int throughOpenings)
    {
        Dictionary<(Room, VectorInt2), EnemyReachTile> tiles = TilesOf(picture);

        foreach (Room room in level.ExistingRooms.Where(room => PathfindingPreview.RoomIn(room, picture.IsFlipped) == room))
        {
            var all = new EnemyReachCount();
            VectorInt2[] sectors = [.. from x in Enumerable.Range(0, room.NumXSectors) from z in Enumerable.Range(0, room.NumZSectors) select new VectorInt2(x, z)];

            foreach (VectorInt2 sector in sectors)
            {
                (Room, VectorInt2) seen = FloorSeenAt(room, sector, picture.IsFlipped);
                bool isMarked = tiles.TryGetValue(seen, out EnemyReachTile tile);
                EnemyReachCount count = picture.Count(room, [sector]);

                Assert.AreEqual((1, isMarked ? 1 : 0, isMarked && tile.OnlyThroughBoxSectors ? 1 : 0), (count.Sectors, count.Reached, count.OnlyThroughBoxSectors), $"{name}: {room.Name} {sector}, seen {seen}");
                Assert.IsFalse(isMarked && count.WithoutBox > 0, name);
                all = new EnemyReachCount(all.Sectors + 1, all.WithoutBox + count.WithoutBox, all.Reached + count.Reached, all.OnlyThroughBoxSectors + count.OnlyThroughBoxSectors);
                reached += count.Reached;
                throughOpenings += isMarked && seen.Item1 != room ? 1 : 0;
            }

            Assert.AreEqual(all, picture.Count(room, sectors), name);
        }
    }

    // A marked sector has a line on each side where the floor that is seen next to it is not marked, and the sector of the enemy on all sides.
    private static void AssertLines(EnemyReachPicture picture, string name)
    {
        Dictionary<(Room, VectorInt2), EnemyReachTile> tiles = TilesOf(picture);
        EnemyReachEnd from = picture.Area!.From;
        (Room, VectorInt2) start = FloorSeenAt(from.Room, new VectorInt2(from.X, from.Z), picture.IsFlipped);

        foreach (EnemyReachRoom room in picture.Floor.Rooms)
        {
            var lines = new HashSet<(VectorInt2 Sector, VectorInt2 Side)>();

            foreach (Vector3[] triangle in picture.Floor.Vertices.Slice(room.Outline.First, room.Outline.Count).ToArray().Chunk(3))
            {
                Vector3 middle = ((triangle[0] + triangle[1] + triangle[2]) / 3.0f - room.Position) / Level.SectorSizeUnit;
                var sector = new VectorInt2((int)middle.X, (int)middle.Z);

                foreach (VectorInt2 side in s_sides)
                {
                    // How far the middle is from the side, and from the nearer end of it, where the lines of two sides meet.
                    float along = side.X != 0 ? middle.Z - sector.Y : middle.X - sector.X;
                    float across = side.X != 0 ? middle.X - sector.X : middle.Z - sector.Y;
                    float distance = side.X + side.Y < 0 ? across : 1.0f - across;

                    if (distance < 1.0f / 16.0f && along is > 1.0f / 16.0f and < 15.0f / 16.0f)
                        lines.Add((sector, side));
                }
            }

            foreach (EnemyReachTile tile in room.Tiles)
            {
                foreach (VectorInt2 side in s_sides)
                {
                    bool isStart = (room.Room, tile.Sector) == start;
                    bool ends = !tiles.ContainsKey(FloorSeenAt(room.Room, tile.Sector + side, picture.IsFlipped));

                    Assert.AreEqual(isStart || ends, lines.Contains((tile.Sector, side)), $"{name}: {room.Room.Name} {tile.Sector} side {side}");
                }
            }
        }
    }

    private static readonly VectorInt2[] s_sides = [new(-1, 0), new(1, 0), new(0, -1), new(0, 1)];

    // The sector whose floor a user sees at a sector, found without the code under test: the doorway first, then down as long as a half is open.
    private static (Room, VectorInt2) FloorSeenAt(Room room, VectorInt2 sector, bool flipped)
    {
        if (room.GetSector(sector).WallPortal is { } doorway && doorway.Opacity != PortalOpacity.SolidFaces)
            Go(doorway);

        while (room.GetSector(sector).FloorPortal is { } opening && opening.Opacity != PortalOpacity.SolidFaces
            && PortalConnections.OfFloor(room, sector, includeGhostBlock: true).AnyType != RoomConnectionType.NoPortal)
        {
            Go(opening);
        }

        return (room, sector);

        void Go(PortalInstance portal)
        {
            Room next = flipped && portal.AdjoiningRoom.AlternateRoom is { } flipRoom ? flipRoom : portal.AdjoiningRoom;

            sector = new VectorInt2(sector.X + room.Position.X - next.Position.X, sector.Y + room.Position.Z - next.Position.Z);
            room = next;
        }
    }

    // Pools of one to four clicks, halls over them and rooms over the halls, two by two of each, at several heights, in any order in the level, with openings, doorways, steps, walls, ghost blocks
    // and flip rooms.
    private static (Level Level, Room[] Rooms) CreateLevel(Random random, TRVersion.Game version)
    {
        var builder = new LevelBuilder(version);
        var grid = new RoomBuilder[2, 2, 3];
        int depth = random.Next(1, 5);
        int bottom = random.Next(4) switch { 0 => 0, 1 => -30, 2 => 7, _ => 20 };
        int[] slots = [.. Enumerable.Range(0, 12).OrderBy(_ => random.Next())];
        var all = new List<RoomBuilder>();

        foreach ((int x, int y, int z) in from y in Enumerable.Range(0, 3) from x in Enumerable.Range(0, 2) from z in Enumerable.Range(0, 2) select (x, y, z))
        {
            int height = y == 0 ? depth : 6;
            int floor = bottom + (y == 0 ? 0 : depth + (y - 1) * 6);
            RoomBuilder room = builder.AddRoom($"{x}{z}{y}", RoomSize, RoomSize, new VectorInt3(x * 4, floor * Click, z * 4), slots[all.Count], height * Click);

            if (random.Next(10) < (y == 0 ? 7 : 1))
                room.Room.Properties.Type = RoomType.Water;

            for (int i = random.Next(8); i > 0; i--)
                Change(room, height);

            grid[x, z, y] = room;
            all.Add(room);
        }

        for (int y = 0; y < 3; y++)
        {
            for (int other = 0; other < 2; other++)
            {
                if (random.Next(4) > 0)
                    grid[0, other, y].Portal(new RectangleInt2(5, random.Next(1, 3), 5, random.Next(2, 5)), PortalDirection.WallPositiveX, grid[1, other, y].Room, Opacity());

                if (random.Next(4) > 0)
                    grid[other, 0, y].Portal(new RectangleInt2(random.Next(1, 3), 5, random.Next(2, 5), 5), PortalDirection.WallPositiveZ, grid[other, 1, y].Room, Opacity());
            }
        }

        foreach ((int x, int y, int z) in from y in Enumerable.Range(1, 2) from x in Enumerable.Range(0, 2) from z in Enumerable.Range(0, 2) select (x, y, z))
        {
            if (random.Next(5) > 0)
                grid[x, z, y].Portal(new RectangleInt2(random.Next(1, 3), random.Next(1, 3), random.Next(2, 5), random.Next(2, 5)), PortalDirection.Floor, grid[x, z, y - 1].Room, Opacity());
        }

        foreach (RoomBuilder room in all.ToArray())
        {
            if (random.Next(4) == 0)
            {
                RoomBuilder flip = builder.AddFlipRoom(room.Room, (short)random.Next(1, 3));

                flip.Floor(new RectangleInt2(2, 2, 3, 3), random.Next(2) * Click);

                if (random.Next(3) == 0)
                    flip.Room.Properties.Type = room.Room.Properties.Type == RoomType.Water ? RoomType.Normal : RoomType.Water;

                all.Add(flip);
            }

            if (random.Next(4) == 0)
                room.GhostBlock(random.Next(1, 5), random.Next(1, 5), new SectorSurface { XnZp = Click, XpZp = Click, XpZn = Click, XnZn = Click }, default);
        }

        return (builder.Build(), [.. all.Select(static room => room.Room)]);

        PortalOpacity Opacity()
            => random.Next(6) switch { 0 => PortalOpacity.SolidFaces, 1 => PortalOpacity.TraversableFaces, _ => PortalOpacity.None };

        void Change(RoomBuilder room, int height)
        {
            int x = random.Next(1, 5);
            int z = random.Next(1, 5);
            var area = new RectangleInt2(x, z, x, z);

            switch (random.Next(7))
            {
                case 0: room.Walls(area); break;
                case 1: room.Flags(area, SectorFlags.Box); break;
                case 2: room.Flags(area, SectorFlags.Monkey); break;
                case 3: room.Flags(area, SectorFlags.NotWalkableFloor); break;
                case 4: room.FloorCorners(x, z, 0, 0, Click, 0); break;
                case 5: room.FloorCorners(x, z, 0, Click, 0, Click, (DiagonalSplit)random.Next(1, 5)); break;
                default: room.Floor(area, random.Next(1, Math.Min(4, height + 1)) * Click); break;
            }
        }
    }
}
