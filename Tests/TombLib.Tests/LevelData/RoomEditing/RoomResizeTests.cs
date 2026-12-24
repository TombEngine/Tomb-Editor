using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.RoomEditing;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.LevelData.RoomEditing;

/// <summary>
/// The rules of the Resize room window that <c>rooms.resize</c> shares: the new area from the moves of the four sides, how far a side may move while the side across moves, and the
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
        Assert.IsTrue(default(RoomSides).IsNone);
        Assert.IsFalse(new RoomSides(0, 0, 0, 1).IsNone);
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
}
