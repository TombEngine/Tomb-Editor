using TestSupport;
using TombLib.LevelData;

namespace TombLib.Tests.LevelData.Compilers.Pathfinding;

/// <summary>Whether an enemy crosses a pit on ghost blocks that close the portal in its floor.</summary>
[TestClass]
public class GhostBridgePathfindingTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR4, "FloorBridge")]
    [DataRow(TRVersion.Game.TR4, "CeilingBridge")]
    [DataRow(TRVersion.Game.TombEngine, "FloorBridge")]
    [DataRow(TRVersion.Game.TombEngine, "CeilingBridge")]
    public void AnEnemyCrossesAPitOnGhostBlocksThatCloseItsPortal(TRVersion.Game version, string roomName)
    {
        Level level = PathfindingLevels.Build("GhostBridges", version);
        var zones = new PathfindingZones(level);
        Room room = level.ExistingRooms.Single(room => room.Name == roomName);

        Assert.IsTrue(zones.Join(flipped: false, room, new VectorInt2(1, 2), room, new VectorInt2(8, 2)));

        // The lane beside the bridge is the pit, too deep to step out of.
        Assert.IsFalse(zones.Join(flipped: false, room, new VectorInt2(3, 4), room, new VectorInt2(8, 2)));
    }
}
