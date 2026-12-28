using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.RoomEditing;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.LevelData.RoomEditing;

/// <summary>
/// The rules of the Resize room window: the new area from the moves of the four sides, how far a side may move while the side across moves, and the
/// largest size of a room with and without oversized rooms.
/// </summary>
[TestClass]
public class RoomResizeTests
{
    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    public void TheNewAreaGrowsOutwardsFromEachSide()
    {
        RectangleInt2 area = RoomResize.NewArea(new VectorInt2(10, 8), new RoomSides(West: 2, East: 1, South: 3, North: -1));

        Assert.AreEqual(new RectangleInt2(-2, -3, 10, 6), area, "West and south move the start below 0; east and north move the end.");
    }

    [TestMethod]
    public void NoMoveKeepsTheArea()
    {
        RectangleInt2 area = RoomResize.NewArea(new VectorInt2(5, 6), default);

        Assert.AreEqual(new RectangleInt2(0, 0, 4, 5), area);
    }

    [TestMethod]
    public void ASideMovesWithinTheMinimumAndTheMaximumSize()
    {
        (int min, int max) = RoomResize.SideRange(size: 10, opposite: 2, maxDimensions: 32);

        Assert.AreEqual(3 - 10 - 2, min, "The room keeps at least 3 sectors with its border walls.");
        Assert.AreEqual(32 - 10 - 2, max);
    }

    [TestMethod]
    [DataRow(20, 5, 5, 5, 5, DisplayName = "Not too large")]
    [DataRow(20, 5, 10, 5, 7, DisplayName = "The higher side first")]
    [DataRow(20, 15, 2, 12, 0, DisplayName = "Then the lower side")]
    [DataRow(40, 3, 2, 0, -8, DisplayName = "The rest from the higher side")]
    [DataRow(20, -2, 18, -2, 14, DisplayName = "A side that shrinks stays")]
    public void TwoSidesThatGrowTooMuchAreCutInOrder(int size, int low, int high, int fittingLow, int fittingHigh)
        => Assert.AreEqual((fittingLow, fittingHigh), RoomResize.FitSides(size, low, high, maxDimensions: 32));

    [TestMethod]
    public void TheMaximumSizeIsTheEngineSizeUnlessOversizedRoomsAreAllowed()
    {
        Assert.AreEqual(32, RoomResize.MaxDimensions(32, allowOversized: false));
        Assert.AreEqual(RoomResize.MaxOversizedDimensions, RoomResize.MaxDimensions(32, allowOversized: true));
    }

    [TestMethod]
    public void TheClassicEnginesTakeRoomsOf32Sectors()
        => Assert.AreEqual(32, EngineSpec.Of(TRVersion.Game.TR4).LimitOf(Limit.RoomDimensions));

    [TestMethod]
    public void AnAreaLargerThanTheEngineSizeIsOversized()
    {
        Assert.IsFalse(RoomResize.IsOversized(RoomResize.NewArea(new VectorInt2(32, 10), default), 32));
        Assert.IsTrue(RoomResize.IsOversized(RoomResize.NewArea(new VectorInt2(33, 10), default), 32));
    }

    [TestMethod]
    [DataRow(0, false, DisplayName = "The room as it is")]
    [DataRow(1, false, DisplayName = "The trigger is beside the new border wall")]
    [DataRow(2, true, DisplayName = "The trigger is under the new border wall")]
    public void AResizeRemovesTheTriggersOutsideTheNewBorderWalls(int cut, bool removes)
    {
        Room room = CreateRoom();

        // The portal in the floor over the whole room never counts.
        AddPortal(room, new VectorInt3(0, -3072, 0), new RectangleInt2(1, 1, 8, 8), PortalDirection.Floor);
        room.AddObject(room.Level, new TriggerInstance(new RectangleInt2(2, 2, 2, 2)));

        Assert.AreEqual(removes, RoomResize.RemovesPortalsOrTriggers(room, new RectangleInt2(cut, cut, 9, 9)));
    }

    [TestMethod]
    [DataRow(-1, true, DisplayName = "The wall of the portal moves inwards")]
    [DataRow(0, false, DisplayName = "The wall of the portal stays")]
    [DataRow(1, true, DisplayName = "The wall of the portal moves outwards")]
    public void APortalInAWallGoesWhenItsWallMoves(int grow, bool removes)
    {
        Room room = CreateRoom();

        AddPortal(room, new VectorInt3(8, 0, 0), new RectangleInt2(9, 1, 9, 8), PortalDirection.WallPositiveX);

        var area = new RectangleInt2(0, 0, 9 + grow, 9);

        Assert.AreEqual(removes, RoomResize.RemovesPortalsOrTriggers(room, area));

        RoomArea.Resize(room, room.Level, area);

        Assert.AreEqual(!removes, room.Portals.Any());
    }

    [TestMethod]
    [DataRow(PortalDirection.WallNegativeX)]
    [DataRow(PortalDirection.WallPositiveX)]
    [DataRow(PortalDirection.WallNegativeZ)]
    [DataRow(PortalDirection.WallPositiveZ)]
    public void ARoomThatGrowsKeepsOnlyThePortalsInTheWallsThatStay(PortalDirection grown)
    {
        Room room = CreateRoom();

        AddPortal(room, new VectorInt3(-8, 0, 0), new RectangleInt2(0, 1, 0, 8), PortalDirection.WallNegativeX);
        AddPortal(room, new VectorInt3(8, 0, 0), new RectangleInt2(9, 1, 9, 8), PortalDirection.WallPositiveX);
        AddPortal(room, new VectorInt3(0, 0, -8), new RectangleInt2(1, 0, 8, 0), PortalDirection.WallNegativeZ);
        AddPortal(room, new VectorInt3(0, 0, 8), new RectangleInt2(1, 9, 8, 9), PortalDirection.WallPositiveZ);

        int Growth(PortalDirection side) => grown == side ? 2 : 0;

        RoomArea.Resize(room, room.Level, RoomResize.NewArea(room.SectorSize, new RoomSides(
            Growth(PortalDirection.WallNegativeX), Growth(PortalDirection.WallPositiveX), Growth(PortalDirection.WallNegativeZ), Growth(PortalDirection.WallPositiveZ))));

        PortalDirection[] expected = [.. new[] { PortalDirection.WallNegativeX, PortalDirection.WallPositiveX, PortalDirection.WallNegativeZ, PortalDirection.WallPositiveZ }.Where(side => side != grown)];

        CollectionAssert.AreEquivalent(expected, room.Portals.Select(static portal => portal.Direction).ToArray());
    }

    private static Room CreateRoom()
    {
        var level = Level.CreateSimpleLevel(TRVersion.Game.TR4);

        return level.Rooms[0] = new Room(level, 10, 10, Vector3.One);
    }

    private static void AddPortal(Room room, VectorInt3 position, RectangleInt2 area, PortalDirection direction)
    {
        var neighbor = new Room(room.Level, 10, 10, Vector3.One) { Position = position };

        room.Level.Rooms[Array.IndexOf(room.Level.Rooms, null)] = neighbor;
        room.AddObject(room.Level, new PortalInstance(area, direction, neighbor));
    }
}
