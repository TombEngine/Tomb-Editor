using System.Numerics;
using TombEditor.Selection;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Selection;

/// <summary>The heights that the status bar shows for the selection: a shape counts its own sectors, not the rest of its bounds.</summary>
[TestClass]
public sealed class SectorRegionHeightsTests
{
    [TestMethod]
    public void AShapeLeavesOutTheSectorsOfItsBoundsThatItDoesNotHold()
    {
        var room = new Room(Level.CreateSimpleLevel(), 10, 10, Vector3.One);
        room.Sectors[3, 3].Floor.SetHeight(-1024);
        room.Sectors[3, 3].Ceiling.SetHeight(4096);
        SectorRegion ring = new SectorRegion(new RectangleInt2(2, 2, 4, 4)).Without(new VectorInt2(3, 3));

        Assert.AreEqual(0, SectorRegionHeights.LowestFloor(room, ring));
        Assert.AreEqual(Room.DefaultHeight, SectorRegionHeights.HighestCeiling(room, ring));
        Assert.AreEqual(-1024, SectorRegionHeights.LowestFloor(room, ring.With(new VectorInt2(3, 3))));
        Assert.AreEqual(4096, SectorRegionHeights.HighestCeiling(room, ring.With(new VectorInt2(3, 3))));
    }
}
