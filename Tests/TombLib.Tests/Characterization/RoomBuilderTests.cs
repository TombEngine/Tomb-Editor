using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Tests.Characterization;

/// <summary>
/// The shapes of <see cref="RoomBuilder"/>. Synthetic levels and their goldens are built with it, so a slope that rises the wrong way or a wall the editor
/// could not make would be recorded as truth; these tests pin the shapes against what the editor makes.
/// </summary>
[TestClass]
public class RoomBuilderTests
{
    /// <summary>The interior area that the slope and step tests shape: three by three sectors, away from the border walls.</summary>
    private static readonly RectangleInt2 s_area = new(1, 1, 3, 3);

    [TestMethod]
    [DataRow(Direction.PositiveX)]
    [DataRow(Direction.NegativeX)]
    [DataRow(Direction.PositiveZ)]
    [DataRow(Direction.NegativeZ)]
    public void AFloorSlopeIsOneSurfaceThatRisesTowardItsDirection(Direction rising)
    {
        Room room = NewRoom().FloorSlope(s_area, rising, risePerSector: 256, baseHeight: 512).Room;

        AssertSharedEdgesMatch(room, floor: true);
        AssertRise(room, rising, floor: true, perSector: 256, baseHeight: 512, flat: false);
    }

    [TestMethod]
    [DataRow(Direction.PositiveX)]
    [DataRow(Direction.NegativeX)]
    [DataRow(Direction.PositiveZ)]
    [DataRow(Direction.NegativeZ)]
    public void ACeilingSlopeShapesTheCeilingAndLeavesTheFloor(Direction rising)
    {
        Room room = NewRoom().CeilingSlope(s_area, rising, risePerSector: -256, baseHeight: 3072).Room;

        AssertSharedEdgesMatch(room, floor: false);
        AssertRise(room, rising, floor: false, perSector: -256, baseHeight: 3072, flat: false);
        AssertFlat(room, floor: true, height: 0);
    }

    [TestMethod]
    [DataRow(Direction.PositiveX)]
    [DataRow(Direction.NegativeX)]
    [DataRow(Direction.PositiveZ)]
    [DataRow(Direction.NegativeZ)]
    public void FloorStepsAreFlatRowsThatDifferByTheStepHeight(Direction rising)
    {
        Room room = NewRoom().FloorSteps(s_area, rising, stepHeight: 384, baseHeight: 128).Room;

        AssertRise(room, rising, floor: true, perSector: 384, baseHeight: 128, flat: true);
    }

    [TestMethod]
    [DataRow(Direction.PositiveX)]
    [DataRow(Direction.NegativeZ)]
    public void CeilingStepsShapeTheCeilingAndLeaveTheFloor(Direction rising)
    {
        Room room = NewRoom().CeilingSteps(s_area, rising, stepHeight: -256, baseHeight: 2560).Room;

        AssertRise(room, rising, floor: false, perSector: -256, baseHeight: 2560, flat: true);
        AssertFlat(room, floor: true, height: 0);
    }

    [TestMethod]
    public void WallsLeaveTheBorderWallsAndRemoveDiagonalSplits_AsTheEditorDoes()
    {
        RoomBuilder builder = NewRoom()
            .FloorCorners(2, 2, xnZp: 256, xpZp: 0, xpZn: 0, xnZn: 0, split: DiagonalSplit.XnZp)
            .CeilingCorners(2, 2, xnZp: 3072, xpZp: 3072, xpZn: 3072, xnZn: 2816, split: DiagonalSplit.XpZn);

        Room room = builder.Walls(new RectangleInt2(0, 2, 4, 2)).Room;

        Assert.AreEqual(SectorType.BorderWall, room.Sectors[0, 2].Type, "A border wall in the area stays a border wall.");
        Assert.AreEqual(SectorType.BorderWall, room.Sectors[4, 2].Type, "A border wall in the area stays a border wall.");

        for (int x = 1; x <= 3; x++)
        {
            Sector sector = room.Sectors[x, 2];

            Assert.AreEqual(SectorType.Wall, sector.Type, $"The sector ({x}, 2) is a wall.");
            Assert.AreEqual(DiagonalSplit.None, sector.Floor.DiagonalSplit, $"The sector ({x}, 2) is a full wall, not a diagonal one.");
            Assert.AreEqual(DiagonalSplit.None, sector.Ceiling.DiagonalSplit, $"The sector ({x}, 2) is a full wall, not a diagonal one.");
        }
    }

    [TestMethod]
    public void ADiagonalWallIsAWallWithTheSameSplitOnFloorAndCeiling_AndNeverABorderWall()
    {
        RoomBuilder builder = NewRoom().DiagonalWall(2, 2, DiagonalSplit.XpZn);
        Sector sector = builder.Room.Sectors[2, 2];

        Assert.AreEqual(SectorType.Wall, sector.Type);
        Assert.AreEqual(DiagonalSplit.XpZn, sector.Floor.DiagonalSplit);
        Assert.AreEqual(DiagonalSplit.XpZn, sector.Ceiling.DiagonalSplit);
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => builder.DiagonalWall(0, 2, DiagonalSplit.XpZn));
        Assert.AreEqual(SectorType.BorderWall, builder.Room.Sectors[0, 2].Type, "The rejected border wall is unchanged.");
    }

    [TestMethod]
    public void APortalAddedAfterTheFlipRoomIsCopiedToTheFlipRoom()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder first = builder.AddRoom("First", 6, 6);
        RoomBuilder second = builder.AddRoom("Second", 6, 6, new VectorInt3(4, 0, 0));
        RoomBuilder flipped = builder.AddFlipRoom(first.Room, group: 1);

        first.Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, second.Room);
        builder.Build();

        PortalInstance inFirst = first.Room.Portals.Single();
        PortalInstance inFlipped = flipped.Room.Portals.Single();
        PortalInstance inSecond = second.Room.Portals.Single();

        Assert.AreEqual(inFirst.Area, inFlipped.Area, "The flip room has the same portal.");
        Assert.AreEqual(inFirst.Direction, inFlipped.Direction);
        Assert.AreSame(second.Room, inFlipped.AdjoiningRoom);
        Assert.AreEqual(PortalDirection.WallNegativeX, inSecond.Direction, "The opposite portal faces back.");
        Assert.AreEqual(new RectangleInt2(0, 1, 0, 4), inSecond.Area, "The opposite portal is on the border of the second room.");
        Assert.AreSame(first.Room, inSecond.AdjoiningRoom);
    }

    /// <summary>A five by five room: a flat floor at 0 and three by three sectors inside its border walls.</summary>
    private static RoomBuilder NewRoom()
        => new LevelBuilder(TRVersion.Game.TR4).AddRoom("Room", 5, 5);

    /// <summary>Checks that every two neighbouring sectors of the area have the same heights on the edge they share, so the area is one surface.</summary>
    private static void AssertSharedEdgesMatch(Room room, bool floor)
    {
        for (int x = s_area.X0; x <= s_area.X1; x++)
        {
            for (int z = s_area.Y0; z <= s_area.Y1; z++)
            {
                SectorSurface surface = Surface(room, x, z, floor);

                if (x < s_area.X1)
                {
                    SectorSurface next = Surface(room, x + 1, z, floor);
                    Assert.AreEqual(surface.XpZp, next.XnZp, $"The edge between ({x}, {z}) and ({x + 1}, {z}) on positive Z.");
                    Assert.AreEqual(surface.XpZn, next.XnZn, $"The edge between ({x}, {z}) and ({x + 1}, {z}) on negative Z.");
                }

                if (z < s_area.Y1)
                {
                    SectorSurface next = Surface(room, x, z + 1, floor);
                    Assert.AreEqual(surface.XnZp, next.XnZn, $"The edge between ({x}, {z}) and ({x}, {z + 1}) on negative X.");
                    Assert.AreEqual(surface.XpZp, next.XpZn, $"The edge between ({x}, {z}) and ({x}, {z + 1}) on positive X.");
                }
            }
        }
    }

    /// <summary>
    /// Checks the heights of the area against a surface that starts at <paramref name="baseHeight"/> on its low side and changes by
    /// <paramref name="perSector"/> for each sector toward <paramref name="rising"/>: either flat sectors (steps) or sectors whose rising edge is higher
    /// than their low edge (a slope). Sectors side by side across the direction have the same heights.
    /// </summary>
    private static void AssertRise(Room room, Direction rising, bool floor, int perSector, int baseHeight, bool flat)
    {
        (int stepX, int stepZ) = rising switch
        {
            Direction.PositiveX => (1, 0),
            Direction.NegativeX => (-1, 0),
            Direction.PositiveZ => (0, 1),
            _ => (0, -1)
        };

        for (int x = s_area.X0; x <= s_area.X1; x++)
        {
            for (int z = s_area.Y0; z <= s_area.Y1; z++)
            {
                // How far the sector is from the low side of the area, in sectors.
                int index = stepX > 0 ? x - s_area.X0 : stepX < 0 ? s_area.X1 - x : stepZ > 0 ? z - s_area.Y0 : s_area.Y1 - z;
                int low = baseHeight + index * perSector;
                int high = flat ? low : low + perSector;
                SectorSurface surface = Surface(room, x, z, floor);

                // The corners on the side the surface rises toward have the high height, the others the low one.
                Assert.AreEqual(Expected(stepX, stepZ, -1, +1, low, high), surface.XnZp, $"({x}, {z}) corner XnZp toward {rising}.");
                Assert.AreEqual(Expected(stepX, stepZ, +1, +1, low, high), surface.XpZp, $"({x}, {z}) corner XpZp toward {rising}.");
                Assert.AreEqual(Expected(stepX, stepZ, +1, -1, low, high), surface.XpZn, $"({x}, {z}) corner XpZn toward {rising}.");
                Assert.AreEqual(Expected(stepX, stepZ, -1, -1, low, high), surface.XnZn, $"({x}, {z}) corner XnZn toward {rising}.");
            }
        }
    }

    /// <summary>Gets the height of a corner, given by the signs of its X and Z, of a sector that rises from low to high toward a step.</summary>
    private static int Expected(int stepX, int stepZ, int cornerX, int cornerZ, int low, int high)
        => stepX * cornerX + stepZ * cornerZ > 0 ? high : low;

    private static void AssertFlat(Room room, bool floor, int height)
    {
        for (int x = s_area.X0; x <= s_area.X1; x++)
        {
            for (int z = s_area.Y0; z <= s_area.Y1; z++)
            {
                SectorSurface surface = Surface(room, x, z, floor);
                CollectionAssert.AreEqual(new[] { height, height, height, height }, new[] { surface.XnZp, surface.XpZp, surface.XpZn, surface.XnZn }, $"({x}, {z}) is untouched.");
            }
        }
    }

    private static SectorSurface Surface(Room room, int x, int z, bool floor)
        => floor ? room.Sectors[x, z].Floor : room.Sectors[x, z].Ceiling;
}
