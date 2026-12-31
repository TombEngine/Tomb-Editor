using System.Numerics;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;

namespace TombEditor.Tests.SectorEditing;

/// <summary>
/// The raise and lower of a region: a plain raise moves the region and nothing around it, a smooth raise also lifts the corners of the sectors around that the region touches, and the
/// geometry of the region is rebuilt once, after the sectors moved.
/// </summary>
[TestClass]
public sealed class SectorRegionRaiseTests
{
    private const int Step = Level.FullClickHeight;

    private static readonly RectangleInt2 s_area = new(2, 2, 3, 3);

    [TestMethod]
    public void APlainRaiseMovesTheWholeRegion_AndNothingAroundIt()
    {
        Room room = CreateRoom();
        var rebuilt = new List<(Room Room, RectangleInt2 Area)>();

        Raise(room, smooth: false, rebuilt);

        AssertRegionRaised(room);
        Assert.AreEqual(0, room.Sectors[1, 2].Floor.Max, "The sector west of the region.");
        Assert.AreEqual(0, room.Sectors[1, 1].Floor.Max, "The sector south west of the region.");
        CollectionAssert.AreEqual(new[] { (room, s_area) }, rebuilt, "The region is rebuilt once, at the end.");
    }

    [TestMethod]
    public void ASmoothRaiseAlsoLiftsTheCornersOfTheSectorsAroundThatTouchTheRegion()
    {
        Room room = CreateRoom();
        var rebuilt = new List<(Room Room, RectangleInt2 Area)>();

        Raise(room, smooth: true, rebuilt);

        AssertRegionRaised(room);

        // West of the region: its east corners touch the region.
        Sector west = room.Sectors[1, 2];
        Assert.AreEqual(Step, west.Floor.XpZp);
        Assert.AreEqual(Step, west.Floor.XpZn);
        Assert.AreEqual(0, west.Floor.XnZp);
        Assert.AreEqual(0, west.Floor.XnZn);

        // South west of the region: only its north east corner touches it.
        Sector southWest = room.Sectors[1, 1];
        Assert.AreEqual(Step, southWest.Floor.XpZp);
        Assert.AreEqual(0, southWest.Floor.XnZp + southWest.Floor.XpZn + southWest.Floor.XnZn);

        Assert.AreEqual(0, room.Sectors[5, 5].Floor.Max, "A sector that does not touch the region.");
        CollectionAssert.AreEqual(new[] { (room, s_area) }, rebuilt);
    }

    private static void Raise(Room room, bool smooth, List<(Room Room, RectangleInt2 Area)> rebuilt)
    {
        SectorRegionRaise.Apply(room, s_area, ArrowType.EntireFace, SectorVerticalPart.QA, Step, smooth, oppositeDiagonalCorner: false, autoSwitchDiagonals: false,
            autoUpdateThroughPortal: true, grabbedFace: false, raiseConnectedHalves: false, (rebuiltRoom, area) => rebuilt.Add((rebuiltRoom, area)));
    }

    private static void AssertRegionRaised(Room room)
    {
        for (int x = s_area.X0; x <= s_area.X1; x++)
        {
            for (int z = s_area.Y0; z <= s_area.Y1; z++)
            {
                Assert.AreEqual(Step, room.Sectors[x, z].Floor.Min, $"({x}, {z})");
                Assert.AreEqual(Step, room.Sectors[x, z].Floor.Max, $"({x}, {z})");
            }
        }
    }

    // Seven by seven sectors, floors at 0 and ceilings twelve steps up.
    private static Room CreateRoom()
        => new(Level.CreateSimpleLevel(), 7, 7, Vector3.One);
}
