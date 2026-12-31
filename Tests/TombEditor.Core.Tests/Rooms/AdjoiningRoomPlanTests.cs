using System.Numerics;
using TombEditor.Rooms;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Rooms;

[TestClass]
public sealed class AdjoiningRoomPlanTests
{
    private const int SizeX = 12;
    private const int SizeZ = 10;

    // The sector at <3, 4> has a floor of 512, and the one at <1, 4> beside the wall a ceiling of 2048.
    private static readonly RectangleInt2 s_inside = new(3, 4, 5, 6);

    [TestMethod]
    [DataRow(PortalDirection.WallNegativeX, 0, true)]
    [DataRow(PortalDirection.WallNegativeX, 1, false)]
    [DataRow(PortalDirection.WallPositiveX, SizeX - 1, true)]
    [DataRow(PortalDirection.WallPositiveX, 0, false)]
    [DataRow(PortalDirection.Ceiling, 4, true)]
    [DataRow(PortalDirection.Floor, 4, true)]
    public void ARoomAtASideNeedsTheWallOfThatSide(PortalDirection direction, int x, bool touches)
        => Assert.AreEqual(touches, AdjoiningRoomPlan.TouchesWall(CreateRoom(), new RectangleInt2(x, 2, x, 4), direction));

    [TestMethod]
    [DataRow(PortalDirection.WallNegativeZ, 0, true)]
    [DataRow(PortalDirection.WallNegativeZ, SizeZ - 1, false)]
    [DataRow(PortalDirection.WallPositiveZ, SizeZ - 1, true)]
    [DataRow(PortalDirection.WallPositiveZ, SizeX - 1, false)]
    public void ARoomInFrontOrAtTheBackNeedsTheWallOfThatSide(PortalDirection direction, int z, bool touches)
        => Assert.AreEqual(touches, AdjoiningRoomPlan.TouchesWall(CreateRoom(), new RectangleInt2(2, z, 4, z), direction));

    [TestMethod]
    public void ARoomAtAWallTakesTheHeightsOfTheSectorsBeforeTheWall()
    {
        AdjoiningRoomPlan left = Plan(new RectangleInt2(0, 4, 0, 6), PortalDirection.WallNegativeX, 5);

        Assert.AreEqual(new VectorInt3(100 - 5, 256, 200 + 3), left.Position);
        Assert.AreEqual(new VectorInt2(7, 5), left.Size);
        Assert.AreEqual(Room.DefaultHeight, left.Height, "The highest ceiling of the sectors before the wall.");
        Assert.AreEqual(new RectangleInt2(6, 1, 6, 3), left.PortalArea);
        Assert.AreEqual(new RectangleInt2(0, 0, 5, 4), left.WallArea, "The column of the portal is no wall.");
        Assert.AreEqual("left", left.Place);

        AdjoiningRoomPlan lower = Plan(new RectangleInt2(0, 4, 0, 4), PortalDirection.WallNegativeX, 5);

        Assert.AreEqual(2048, lower.Height);
    }

    [TestMethod]
    public void EachWallHasItsPlace()
    {
        AdjoiningRoomPlan right = Plan(new RectangleInt2(SizeX - 1, 4, SizeX - 1, 6), PortalDirection.WallPositiveX, 5);

        Assert.AreEqual(new VectorInt3(100 + SizeX - 2, 256, 203), right.Position);
        Assert.AreEqual(new RectangleInt2(0, 1, 0, 3), right.PortalArea);
        Assert.AreEqual(new RectangleInt2(1, 0, 6, 4), right.WallArea);
        Assert.AreEqual("right", right.Place);

        AdjoiningRoomPlan back = Plan(new RectangleInt2(2, 0, 4, 0), PortalDirection.WallNegativeZ, 5);

        Assert.AreEqual(new VectorInt3(101, 256, 195), back.Position);
        Assert.AreEqual(new VectorInt2(5, 7), back.Size);
        Assert.AreEqual(new RectangleInt2(1, 6, 3, 6), back.PortalArea);
        Assert.AreEqual(new RectangleInt2(0, 0, 4, 5), back.WallArea);
        Assert.AreEqual("back", back.Place);

        AdjoiningRoomPlan front = Plan(new RectangleInt2(2, SizeZ - 1, 4, SizeZ - 1), PortalDirection.WallPositiveZ, 5);

        Assert.AreEqual(new VectorInt3(101, 256, 200 + SizeZ - 2), front.Position);
        Assert.AreEqual(new RectangleInt2(1, 0, 3, 0), front.PortalArea);
        Assert.AreEqual(new RectangleInt2(0, 1, 4, 6), front.WallArea);
        Assert.AreEqual("in front", front.Place);
    }

    [TestMethod]
    public void ARoomAboveStandsOnTheHighestCorner_AndOneBelowHangsUnderTheLowest()
    {
        AdjoiningRoomPlan above = Plan(s_inside, PortalDirection.Ceiling, 1024);

        Assert.AreEqual(new VectorInt3(102, 256 + Room.DefaultHeight, 203), above.Position);
        Assert.AreEqual(new VectorInt2(5, 5), above.Size);
        Assert.AreEqual(1024, above.Height);
        Assert.AreEqual(new RectangleInt2(1, 1, 3, 3), above.PortalArea);
        Assert.AreEqual(new RectangleInt2(0, 0, 4, 4), above.WallArea);
        Assert.AreEqual("above", above.Place);

        AdjoiningRoomPlan below = Plan(new RectangleInt2(3, 4, 3, 4), PortalDirection.Floor, 1024);

        Assert.AreEqual(256 + 512 - 1024, below.Position.Y);
        Assert.AreEqual("below", below.Place);
    }

    private static AdjoiningRoomPlan Plan(RectangleInt2 area, PortalDirection direction, int depth)
        => AdjoiningRoomPlan.At(CreateRoom(), area, new SectorSelection { Region = area }, direction, depth);

    private static Room CreateRoom()
    {
        var level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        var room = new Room(level, SizeX, SizeZ, Vector3.One) { Position = new VectorInt3(100, 256, 200) };

        room.Sectors[3, 4].Floor.SetHeight(512);
        room.Sectors[1, 4].Ceiling.SetHeight(2048);

        return room;
    }
}
