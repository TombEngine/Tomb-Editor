using System.Numerics;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.SectorEditing;

/// <summary>
/// The grid of a wall: its extra floor split, floor, ceiling and extra ceiling split divide the height between the floor and the ceiling around it into thirds or fifths, in whole steps.
/// </summary>
[TestClass]
public sealed class WallGridTests
{
    private const int Step = Level.FullClickHeight;

    [TestMethod]
    [DataRow(false, 0, 4, 8, 12)]
    [DataRow(true, 2, 5, 7, 10)]
    public void AWallBetweenAFloorAndACeilingTwelveStepsApartIsDividedInThirdsOrFifths(bool fiveDivisions, int extraFloor, int floor, int ceiling, int extraCeiling)
    {
        Room room = CreateRoomWithWall();

        WallGrid.Grid(room, Wall, fiveDivisions, Step);

        AssertDivisions(room.Sectors[2, 2], extraFloor, floor, ceiling, extraCeiling);
    }

    [TestMethod]
    public void InSquaresTheWallsOfTheRegionShareOneGrid_FromTheLowestFloorToTheHighestCeiling()
    {
        Room room = CreateRoomWithWall();

        room.Sectors[2, 3].Type = SectorType.Wall;

        // A floor of three steps beside the second wall only; the walls are gridded from the lowest floor around any of them.
        room.Sectors[3, 3].Floor.SetHeight(3 * Step);

        WallGrid.GridSquares(room, new RectangleInt2(2, 2, 2, 3), false, Step);

        AssertDivisions(room.Sectors[2, 2], 0, 4, 8, 12);
        AssertDivisions(room.Sectors[2, 3], 0, 4, 8, 12);
    }

    [TestMethod]
    public void AFloorSectorOfTheRegionIsNotGridded()
    {
        Room room = CreateRoomWithWall();
        Sector floor = room.Sectors[1, 1];

        WallGrid.Grid(room, new RectangleInt2(1, 1, 2, 2), false, Step);

        Assert.AreEqual(0, floor.ExtraFloorSplits.Count);
        Assert.AreEqual(0, floor.Floor.Max);
        Assert.AreEqual(12 * Step, floor.Ceiling.Min);
    }

    private static SectorRegion Wall
        => new RectangleInt2(2, 2, 2, 2);

    // A room of five by five sectors, floors at 0 and ceilings twelve steps up, with a wall in the middle.
    private static Room CreateRoomWithWall()
    {
        var room = new Room(Level.CreateSimpleLevel(), 5, 5, Vector3.One);

        room.Sectors[2, 2].Type = SectorType.Wall;
        return room;
    }

    private static void AssertDivisions(Sector sector, int extraFloor, int floor, int ceiling, int extraCeiling)
    {
        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
        {
            Assert.AreEqual(extraFloor * Step, sector.GetHeight(SectorVerticalPart.Floor2, corner), $"The extra floor split at {corner}.");
            Assert.AreEqual(floor * Step, sector.Floor.GetHeight(corner), $"The floor at {corner}.");
            Assert.AreEqual(ceiling * Step, sector.Ceiling.GetHeight(corner), $"The ceiling at {corner}.");
            Assert.AreEqual(extraCeiling * Step, sector.GetHeight(SectorVerticalPart.Ceiling2, corner), $"The extra ceiling split at {corner}.");
        }
    }
}
