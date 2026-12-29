using System.Numerics;
using TestSupport;
using TombEditor.Pathfinding;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.Tests.Pathfinding;

/// <summary>Which sectors the floor that an enemy can get to has, which of them count as blockable, and that the shapes lie on the real floor with a line round the area.</summary>
[TestClass]
public sealed class EnemyReachFloorTests
{
    private const float Tolerance = 0.51f;
    private const int Click = Level.FullClickHeight;

    // Walks up and down one click.
    private static readonly EnemyLimits s_walker = new() { Habitat = EnemyHabitat.Land, Zone = EnemyZone.Basic, StepUp = Click, Drop = Click };

    [TestMethod]
    public void TheFloorEndsAtAStepThatIsTooHigh()
    {
        LevelBuilder builder = CreateRoom(out RoomBuilder hall);
        hall.Floor(new RectangleInt2(4, 1, 4, 4), 2 * Click);

        EnemyReachFloor floor = Build(hall.Room, 1, 1);
        EnemyReachRoom room = floor.Rooms.Single();

        CollectionAssert.AreEquivalent(Sectors(new RectangleInt2(1, 1, 3, 4)), room.Tiles.Select(static tile => tile.Sector).ToArray());
        Assert.IsTrue(room.Tiles.All(static tile => tile is { HasBoxFlag: false, OnlyThroughBoxSectors: false }));
        Assert.AreEqual(12.0f, AreaOf(floor, room.Ground), 0.001f);
        Assert.AreEqual((0, 0), (room.BoxGround.Count, room.BoxStripes.Count));
        _ = builder;
    }

    [TestMethod]
    public void TheLineRunsRoundTheAreaAndTheSectorOfTheEnemyWithoutCoveringItself()
    {
        CreateRoom(out RoomBuilder hall);

        EnemyReachFloor floor = Build(hall.Room, 2, 3);
        EnemyReachRoom room = floor.Rooms.Single();

        // Four by four sectors with a line on their outer sixteenth, and one sector in the middle with a line of its own.
        const float width = EnemyReachFloorBuilder.OutlineWidth / Level.SectorSizeUnit;
        float expected = 16.0f - MathF.Pow(4.0f - 2.0f * width, 2.0f) + 1.0f - MathF.Pow(1.0f - 2.0f * width, 2.0f);
        Assert.AreEqual(expected, AreaOf(floor, room.Outline), 0.001f);

        foreach (Vector3 vertex in VerticesOf(floor, room.Outline))
        {
            Vector3 local = vertex / Level.SectorSizeUnit;
            bool isAtEdge = MathF.Min(MathF.Min(local.X - 1.0f, 5.0f - local.X), MathF.Min(local.Z - 1.0f, 5.0f - local.Z)) <= width + 0.001f;
            bool isAtEnemy = local is { X: >= 1.999f and <= 3.001f, Z: >= 2.999f and <= 4.001f };
            Assert.IsTrue(isAtEdge || isAtEnemy, vertex.ToString());
        }
    }

    [TestMethod]
    public void ASectorWithTheBoxFlagHasStripesAndTheFloorBehindItSaysSo()
    {
        CreateRoom(out RoomBuilder hall);
        hall.Walls(new RectangleInt2(3, 1, 3, 4)).Flags(new RectangleInt2(3, 2, 3, 2), SectorFlags.Box);
        hall.Room.Sectors[3, 2].Type = SectorType.Floor;

        EnemyReachFloor floor = Build(hall.Room, 1, 1);
        EnemyReachRoom room = floor.Rooms.Single();

        Assert.AreEqual(new EnemyReachTile(new VectorInt2(3, 2), HasBoxFlag: true, OnlyThroughBoxSectors: true), room.Tiles.Single(static tile => tile.HasBoxFlag));
        CollectionAssert.AreEquivalent(Sectors(new RectangleInt2(4, 1, 4, 4)), room.Tiles.Where(static tile => tile is { HasBoxFlag: false, OnlyThroughBoxSectors: true }).Select(static tile => tile.Sector).ToArray());
        Assert.AreEqual(1.0f, AreaOf(floor, room.BoxGround), 0.001f);
        Assert.AreEqual(12.0f, AreaOf(floor, room.Ground), 0.001f);
        Assert.IsTrue(AreaOf(floor, room.BoxStripes) is > 0.05f and < 0.3f);
        Assert.IsTrue(VerticesOf(floor, room.BoxStripes).All(static vertex => vertex.X >= 3 * Level.SectorSizeUnit && vertex.X <= 4 * Level.SectorSizeUnit));
    }

    [TestMethod]
    public void TheShapesLieOnASlopeAndOnBothTrianglesOfAFold()
    {
        CreateRoom(out RoomBuilder hall);
        hall.FloorSlope(new RectangleInt2(3, 1, 3, 4), TombLib.LevelData.SectorEnums.Direction.PositiveX, Click).Floor(new RectangleInt2(4, 1, 4, 4), Click);
        hall.FloorCorners(1, 4, 0, Click / 2, 0, 0);

        EnemyReachFloor floor = Build(hall.Room, 1, 1);
        EnemyReachRoom room = floor.Rooms.Single();

        Assert.AreEqual(16, floor.SectorCount);

        foreach (Vector3 vertex in VerticesOf(floor, room.Ground).Concat(VerticesOf(floor, room.Outline)))
        {
            float x = vertex.X / Level.SectorSizeUnit;
            float z = vertex.Z / Level.SectorSizeUnit;

            if (x is > 2.001f)
                Assert.AreEqual(Math.Clamp(x - 3.0f, 0.0f, 1.0f) * Click, vertex.Y, Tolerance, vertex.ToString());
        }

        Assert.IsTrue(VerticesOf(floor, room.Outline).Any(static vertex => vertex.Y is > 0.0f and < Click / 2));
        Assert.AreEqual((float)(Click / 2), VerticesOf(floor, room.Ground).Where(static vertex => vertex.X <= 2 * Level.SectorSizeUnit).Max(static vertex => vertex.Y));
    }

    [TestMethod]
    public void ASectorThatIsOpenToTheRoomBelowIsShownDownThere()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder below = builder.AddRoom("Below", 6, 6, ceiling: Click);
        RoomBuilder above = builder.AddRoom("Above", 6, 6, new VectorInt3(0, Click, 0));
        above.Portal(new RectangleInt2(2, 2, 3, 3), PortalDirection.Floor, below.Room);

        EnemyReachFloor floor = Build(above.Room, 1, 1);

        EnemyReachRoom shownAbove = floor.Rooms.Single(room => room.Room == above.Room);
        EnemyReachRoom shownBelow = floor.Rooms.Single(room => room.Room == below.Room);
        CollectionAssert.AreEquivalent(
            Sectors(new RectangleInt2(1, 1, 4, 4)).Except(Sectors(new RectangleInt2(2, 2, 3, 3))).ToArray(),
            shownAbove.Tiles.Select(static tile => tile.Sector).ToArray());
        Assert.AreEqual(16, shownBelow.Tiles.Count);

        // The opening is a part of the area, so no line runs round it.
        Assert.IsFalse(VerticesOf(floor, shownAbove.Outline).Any(static vertex => vertex.X is > 2.1f * Level.SectorSizeUnit and < 3.9f * Level.SectorSizeUnit
            && vertex.Z is > 1.1f * Level.SectorSizeUnit and < 4.9f * Level.SectorSizeUnit));
    }

    // The box of a sector that is half open is the one of the floor below, so the solid half says nothing about an enemy up there.
    [TestMethod]
    public void TheSolidHalfOverAPitIsNotShownForAnEnemyInThePit()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder below = builder.AddRoom("Below", 6, 6, ceiling: 8 * Click);
        RoomBuilder above = builder.AddRoom("Above", 6, 6, new VectorInt3(0, 8 * Click, 0));
        above.FloorCorners(2, 2, 0, 0, Click, 0);
        above.Portal(new RectangleInt2(2, 2, 2, 2), PortalDirection.Floor, below.Room);
        builder.Build();

        RoomConnectionType opening = PortalConnections.OfFloor(above.Room, new VectorInt2(2, 2), includeGhostBlock: true).TraversableType;
        Assert.IsFalse(opening is RoomConnectionType.NoPortal or RoomConnectionType.FullPortal, opening.ToString());

        EnemyReachFloor floor = Build(below.Room, 1, 1);
        Assert.AreSame(below.Room, floor.Rooms.Single().Room);
        Assert.AreEqual(16, floor.SectorCount);
    }

    // A tall room is often two rooms, and a bat or a fish hangs in the upper one.
    [TestMethod]
    [DataRow(false, DisplayName = "One room above")]
    [DataRow(true, DisplayName = "Two rooms above")]
    public void AnEnemyOverAnOpeningHasItsLineOnTheFloorBelow(bool isHigher)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder below = builder.AddRoom("Below", 8, 8, ceiling: 8 * Click);
        RoomBuilder above = builder.AddRoom("Above", 8, 8, new VectorInt3(0, 8 * Click, 0), ceiling: 8 * Click);
        RoomBuilder top = builder.AddRoom("Top", 8, 8, new VectorInt3(0, 16 * Click, 0));
        above.Portal(new RectangleInt2(1, 1, 6, 6), PortalDirection.Floor, below.Room);
        top.Portal(new RectangleInt2(1, 1, 6, 6), PortalDirection.Floor, above.Room);
        builder.Build();

        EnemyLimits flyer = new() { Habitat = EnemyHabitat.Air, Zone = EnemyZone.Flyer, SearchesEveryBox = true, StepUp = 100 * Click, Drop = 100 * Click };
        EnemyReachFloor expected = Build(below.Room, 3, 3, flyer);
        EnemyReachFloor floor = Build(isHigher ? top.Room : above.Room, 3, 3, flyer);

        Assert.IsTrue(expected.Rooms.Single().Outline.Count > Build(below.Room, 1, 1, flyer).Rooms.Single().Outline.Count, "The enemy has a line of its own.");
        CollectionAssert.AreEqual(expected.Vertices.ToArray(), floor.Vertices.ToArray());
    }

    [TestMethod]
    public void TheAreaGoesOnThroughAWallPortalWithoutALine()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder first = builder.AddRoom("First", 6, 6);
        RoomBuilder second = builder.AddRoom("Second", 6, 6, new VectorInt3(4, 0, 0));
        PortalInstance portal = first.Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, second.Room);

        EnemyReachFloor open = Build(first.Room, 1, 1);
        Assert.AreEqual(32, open.SectorCount);
        Assert.AreEqual(0, LineAtPortal(open));

        portal.Opacity = PortalOpacity.SolidFaces;
        second.Room.Sectors[0, 1].WallPortal.Opacity = PortalOpacity.SolidFaces;
        EnemyReachFloor closed = Build(first.Room, 1, 1);
        Assert.AreEqual(16, closed.SectorCount);
        Assert.IsTrue(LineAtPortal(closed) > 0);

        // The middle of the side with the portal.
        static int LineAtPortal(EnemyReachFloor floor)
            => VerticesOf(floor, floor.Rooms[0].Outline).Count(static vertex => vertex.X > 4.95f * Level.SectorSizeUnit && vertex.Z is > 1.5f * Level.SectorSizeUnit and < 4.5f * Level.SectorSizeUnit);
    }

    [TestMethod]
    public void ADiagonalWallHasNoFloorAndADiagonalStepHasTwo()
    {
        CreateRoom(out RoomBuilder hall);
        hall.DiagonalWall(3, 3, DiagonalSplit.XnZp);
        hall.FloorCorners(2, 2, Click, Click, 0, Click, DiagonalSplit.XnZp);

        EnemyReachFloor floor = Build(hall.Room, 1, 1);
        EnemyReachRoom room = floor.Rooms.Single();

        Assert.IsFalse(room.Tiles.Any(static tile => tile.Sector == new VectorInt2(3, 3)));
        Assert.IsTrue(room.Tiles.Any(static tile => tile.Sector == new VectorInt2(2, 2)));

        Vector3[] step = [.. VerticesOf(floor, room.Ground).Chunk(3)
            .Where(static triangle => (triangle[0] + triangle[1] + triangle[2]) / (3.0f * Level.SectorSizeUnit) is { X: > 2.0f and < 3.0f, Z: > 2.0f and < 3.0f })
            .SelectMany(static triangle => triangle)];
        Assert.AreEqual(6, step.Length);
        Assert.AreEqual(3, step.Count(static vertex => vertex.Y == Click));
        Assert.AreEqual(3, step.Count(static vertex => vertex.Y == 0.0f));
    }

    [TestMethod]
    public void AGhostBlockIsShownWhereEnemiesStandOnIt()
    {
        CreateRoom(out RoomBuilder hall);
        hall.GhostBlock(3, 3, new SectorSurface { XnZp = Click, XpZp = Click, XpZn = Click, XnZn = Click }, default);

        EnemyReachFloor floor = Build(hall.Room, 1, 1);

        Assert.AreEqual(16, floor.SectorCount);
        Assert.AreEqual((float)Click, VerticesOf(floor, floor.Rooms.Single().Ground).Max(static vertex => vertex.Y));
    }

    [TestMethod]
    public void ARoomThatWasMovedOrResizedIsNotInPlaceAnyMore()
    {
        CreateRoom(out RoomBuilder hall);
        EnemyReachRoom room = Build(hall.Room, 1, 1).Rooms.Single();

        Assert.IsTrue(room.IsInPlace);
        hall.Room.Position += new VectorInt3(0, Click, 0);
        Assert.IsFalse(room.IsInPlace);
    }

    // Every shape of the pathfinding records, for every engine: no sector without a box is shown, and the shapes have whole triangles in their own parts.
    [TestMethod]
    public void EveryLevelHasShapesOnlyWhereTheEnemyGetsTo()
    {
        foreach (TRVersion.Game version in TRVersion.AllVersions)
        {
            foreach (string name in PathfindingLevels.Names)
            {
                Level level = PathfindingLevels.Build(name, version);
                PathfindingPreview preview = PathfindingPreview.Build(level);

                foreach (bool flipped in new[] { false, true })
                {
                    if (preview.Data.Boxes.Count == 0)
                        continue;

                    Room first = level.ExistingRooms.First();
                    EnemyReachArea area = EnemyReach.FindAll(preview, s_walker, flipped, new EnemyPlace(first, 1, 1));
                    EnemyReachFloor floor = EnemyReachFloorBuilder.Build(preview, area, flipped);

                    foreach (EnemyReachRoom room in floor.Rooms)
                    {
                        Assert.IsTrue(room.Tiles.All(tile => area.Boxes[preview.BoxAt(room.Room, tile.Sector.X, tile.Sector.Y)] != EnemyBoxAccess.None), $"{version} {name}");
                        Assert.IsTrue(new[] { room.Ground, room.BoxGround, room.Outline, room.BoxStripes }.All(static part => part.Count % 3 == 0), $"{version} {name}");
                        Assert.AreEqual(PathfindingPreview.RoomIn(room.Room, flipped), room.Room);
                    }

                    Assert.AreEqual(floor.Vertices.Length, floor.Rooms.Sum(static room => room.Ground.Count + room.BoxGround.Count + room.Outline.Count + room.BoxStripes.Count));
                }
            }
        }
    }

    private static LevelBuilder CreateRoom(out RoomBuilder hall)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);

        hall = builder.AddRoom("Hall", 6, 6);
        return builder;
    }

    private static EnemyReachFloor Build(Room room, int x, int z, EnemyLimits? limits = null)
    {
        PathfindingPreview preview = PathfindingPreview.Build(room.Level);
        EnemyReachArea area = EnemyReach.FindAll(preview, limits ?? s_walker, flipped: false, new EnemyPlace(room, x, z));

        return EnemyReachFloorBuilder.Build(preview, area, flipped: false);
    }

    private static VectorInt2[] Sectors(RectangleInt2 area)
        => [.. from x in Enumerable.Range(area.X0, area.Width + 1) from z in Enumerable.Range(area.Y0, area.Height + 1) select new VectorInt2(x, z)];

    private static Vector3[] VerticesOf(EnemyReachFloor floor, VertexRange part)
        => floor.Vertices.Slice(part.First, part.Count).ToArray();

    // The area as it is seen from above, in sectors.
    private static float AreaOf(EnemyReachFloor floor, VertexRange part)
    {
        return VerticesOf(floor, part).Chunk(3).Sum(static triangle =>
        {
            Vector3 cross = Vector3.Cross(triangle[1] - triangle[0], triangle[2] - triangle[0]);
            return MathF.Abs(cross.Y) / 2.0f / (Level.SectorSizeUnit * Level.SectorSizeUnit);
        });
    }
}
