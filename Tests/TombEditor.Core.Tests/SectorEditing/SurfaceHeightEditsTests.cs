using System.Numerics;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.SectorEditing;

/// <summary>
/// The tools that reshape the heights of a floor or a ceiling: smoothing meets the corners around in whole steps, the smooth random keeps the corners that sectors share together, the
/// average keeps whole steps, and a flatten reaches the lowest floor or the highest ceiling of the room.
/// </summary>
[TestClass]
public sealed class SurfaceHeightEditsTests
{
    private const int Step = Level.FullClickHeight;

    [TestMethod]
    public void SmoothingACornerGivesItAndTheCornersThatMeetItTheirAverage_InWholeSteps()
    {
        Room room = CreateRoom();

        // The four sectors around the point (2, 2) meet there at 0, 0, 0 and 4 steps: the average is one step.
        room.Sectors[2, 2].Floor.SetHeight(SectorEdge.XnZn, 4 * Step);

        SurfaceHeightEdits.SmoothCorner(room, 2, 2, SectorEdge.XnZn, SectorVerticalPart.QA, Step);

        Assert.AreEqual(Step, room.Sectors[2, 2].Floor.GetHeight(SectorEdge.XnZn));
        Assert.AreEqual(Step, room.Sectors[1, 2].Floor.GetHeight(SectorEdge.XpZn));
        Assert.AreEqual(Step, room.Sectors[1, 1].Floor.GetHeight(SectorEdge.XpZp));
        Assert.AreEqual(Step, room.Sectors[2, 1].Floor.GetHeight(SectorEdge.XnZp));
        Assert.AreEqual(0, room.Sectors[2, 2].Floor.GetHeight(SectorEdge.XpZp), "The other corners stay.");
    }

    [TestMethod]
    public void SmoothingACornerBesideAPortalGoesByTheHeightsInTheLevel()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        Room low = level.Rooms[0];
        var high = new Room(level, low.NumXSectors, low.NumZSectors, Vector3.One, "High") { Position = low.Position + new VectorInt3(low.NumXSectors - 2, 8 * Step, 0) };
        int last = low.NumXSectors - 2;

        level.Rooms[1] = high;
        low.AddObject(level, new PortalInstance(new RectangleInt2(last + 1, 1, last + 1, low.NumZSectors - 2), PortalDirection.WallPositiveX, high));

        // The floor of the low room goes up to the floor behind the portal, so the four corners at the portal meet at one height.
        foreach (int z in new[] { 2, 3 })
        {
            low.Sectors[last, z].Floor.SetHeight(SectorEdge.XpZn, 8 * Step);
            low.Sectors[last, z].Floor.SetHeight(SectorEdge.XpZp, 8 * Step);
        }

        SurfaceHeightEdits.SmoothCorner(low, last, 2, SectorEdge.XpZp, SectorVerticalPart.QA, Step);

        Assert.AreEqual(8 * Step, low.Sectors[last, 2].Floor.XpZp);
        Assert.AreEqual(8 * Step, low.Sectors[last, 3].Floor.XpZn);
        Assert.AreEqual(0, high.Sectors[1, 2].Floor.XnZp);
        Assert.AreEqual(0, high.Sectors[1, 3].Floor.XnZn);
    }

    [TestMethod]
    public void TheSmoothRandomMovesTheCornersThatSectorsShareTogether_AndOnlyTheSectorsOfTheRegion()
    {
        Room room = CreateRoom(6);
        var area = new RectangleInt2(1, 1, 3, 3);

        SurfaceHeightEdits.SmoothRandom(room, area, 4.0f, SectorVerticalPart.QA, new Random(7), Step);

        bool moved = false;

        for (int x = 1; x <= 3; x++)
        {
            for (int z = 1; z <= 3; z++)
            {
                Sector sector = room.Sectors[x, z];

                for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
                {
                    Assert.AreEqual(0, sector.Floor.GetHeight(corner) % Step, $"({x}, {z}) {corner} is a whole step.");
                    moved |= sector.Floor.GetHeight(corner) != 0;
                }

                if (x < 3)
                {
                    Assert.AreEqual(sector.Floor.XpZp, room.Sectors[x + 1, z].Floor.XnZp, $"({x}, {z}) and its east neighbor share a corner.");
                    Assert.AreEqual(sector.Floor.XpZn, room.Sectors[x + 1, z].Floor.XnZn, $"({x}, {z}) and its east neighbor share a corner.");
                }

                if (z < 3)
                    Assert.AreEqual(sector.Floor.XnZp, room.Sectors[x, z + 1].Floor.XnZn, $"({x}, {z}) and its north neighbor share a corner.");
            }
        }

        Assert.IsTrue(moved, "The seed moves some corner.");
        Assert.AreEqual(0, room.Sectors[4, 4].Floor.Max, "A sector outside the region stays.");
    }

    [TestMethod]
    public void TheAverageOfASectorIsInWholeSteps()
    {
        Room room = CreateRoom();
        Sector sector = room.Sectors[2, 2];

        // 0 + 1 + 2 + 4 steps: the average is 1.75 steps, which becomes one step.
        sector.Floor.SetHeight(SectorEdge.XpZp, Step);
        sector.Floor.SetHeight(SectorEdge.XpZn, 2 * Step);
        sector.Floor.SetHeight(SectorEdge.XnZn, 4 * Step);

        SurfaceHeightEdits.Average(room, new RectangleInt2(2, 2, 2, 2), SectorVerticalPart.QA, Step);

        Assert.AreEqual(Step, sector.Floor.Min);
        Assert.AreEqual(Step, sector.Floor.Max);
    }

    [TestMethod]
    public void AFlattenWithoutAHeightTakesTheLowestFloorOfTheRoom_AndLeavesTheWallsUnlessAsked()
    {
        Room room = CreateRoom();
        var area = new RectangleInt2(1, 1, 2, 1);

        room.Sectors[3, 3].Floor.SetHeight(-2 * Step);
        room.Sectors[1, 1].Floor.SetHeight(3 * Step);
        room.Sectors[2, 1].Type = SectorType.Wall;
        room.Sectors[2, 1].Floor.SetHeight(3 * Step);

        SurfaceHeightEdits.Flatten(room, area, null, ceiling: false, includeWalls: false);

        Assert.AreEqual(-2 * Step, room.Sectors[1, 1].Floor.Max);
        Assert.AreEqual(3 * Step, room.Sectors[2, 1].Floor.Max, "The wall stays.");

        SurfaceHeightEdits.Flatten(room, area, Step, ceiling: false, includeWalls: true);

        Assert.AreEqual(Step, room.Sectors[2, 1].Floor.Max);
    }

    [TestMethod]
    public void ARealignMovesTheCornersToTheNearestStep_AndTellsWhetherItDidAnything()
    {
        Room room = CreateRoom();

        room.Sectors[2, 2].Floor.SetHeight(SectorEdge.XnZn, Step + 100);

        Assert.IsTrue(SurfaceHeightEdits.RealignToStepHeight(room, new RectangleInt2(2, 2, 2, 2), SectorVerticalPart.QA, Step));
        Assert.AreEqual(Step, room.Sectors[2, 2].Floor.GetHeight(SectorEdge.XnZn));
    }

    // Floors at 0 and ceilings twelve steps up.
    private static Room CreateRoom(int size = 5)
        => new(Level.CreateSimpleLevel(), size, size, Vector3.One);
}
