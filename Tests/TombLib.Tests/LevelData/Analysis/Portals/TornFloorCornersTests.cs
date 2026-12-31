using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Tests.LevelData.Analysis.Portals;

/// <summary>
/// A floor corner at a wall portal that only one of the two rooms has is found from the side where it stands; floors that a builder shapes on purpose are not.
/// </summary>
[TestClass]
public class TornFloorCornersTests
{
    [TestMethod]
    [DataRow(1024, "1024 units above", DisplayName = "Raised by 4 clicks")]
    [DataRow(-768, "768 units below", DisplayName = "Lowered by 3 clicks")]
    public void ACornerThatOneRoomMovedIsFoundInThatRoom_WithItsHeightInTheWorld(int height, string expected)
    {
        (LevelBuilder builder, Room west, Room east) = TwoRooms(eastHeight: 512);

        // The floor of the east room is 2 clicks higher in the world, and both rooms have the same floor there.
        RaiseAll(west, 512);
        west.Sectors[4, 2].Floor.XpZp = 512 + height;

        LevelFinding finding = new PortalCheck().Run(builder.Build()).Single();

        Assert.AreEqual((west, new VectorInt2(4, 2), LevelFindingSeverity.Warning), (finding.Room, finding.Sector, finding.Severity));
        StringAssert.Contains(finding.Message.ToString(), expected);
        Assert.AreEqual(0, east.Sectors[1, 2].Floor.Max);
    }

    [TestMethod]
    [DataRow("walkable corner")]
    [DataRow("corner in both rooms")]
    [DataRow("ramp along the portal")]
    [DataRow("ramp to the portal")]
    [DataRow("step at the portal")]
    [DataRow("corner away from the portal")]
    public void AFloorThatABuilderShapesStaysQuiet(string shape)
    {
        (LevelBuilder builder, Room west, Room east) = TwoRooms(eastHeight: 0);
        SectorSurface before = west.Sectors[4, 2].Floor;
        SectorSurface behind = east.Sectors[1, 2].Floor;

        switch (shape)
        {
            case "walkable corner":
                before.XpZp = 512;
                break;

            case "corner in both rooms":
                before.XpZp = behind.XnZp = 1024;
                break;

            case "ramp along the portal":
                before.XnZp = before.XpZp = 1024;
                break;

            case "ramp to the portal":
                before.XpZn = before.XpZp = 1024;
                break;

            case "step at the portal":
                before.SetHeight(1024);
                break;

            case "corner away from the portal":
                before.XnZp = 1024;
                break;
        }

        Assert.AreEqual(0, new PortalCheck().Run(builder.Build()).Count());
    }

    // Two rooms side by side on X, joined by a portal of three sectors.
    private static (LevelBuilder Builder, Room West, Room East) TwoRooms(int eastHeight)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder west = builder.AddRoom("West", 6, 5);
        RoomBuilder east = builder.AddRoom("East", 6, 5, new VectorInt3(4, eastHeight, 0));

        west.Portal(new RectangleInt2(5, 1, 5, 3), PortalDirection.WallPositiveX, east.Room);

        return (builder, west.Room, east.Room);
    }

    private static void RaiseAll(Room room, int height)
    {
        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
                room.Sectors[x, z].Floor.SetHeight(height);
        }
    }
}
