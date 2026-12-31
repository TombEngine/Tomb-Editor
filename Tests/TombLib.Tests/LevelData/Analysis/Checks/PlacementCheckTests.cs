using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Analysis.Checks;

/// <summary>The check of the places: rooms outside the map, things inside a wall and items at one place, and what stands in a wall on purpose.</summary>
[TestClass]
public class PlacementCheckTests
{
    private const uint Wolf = 100;
    private const uint Sarcophagus = 421;
    private const uint PuzzleItem = 500;
    private const uint Door = 850;

    [TestMethod]
    public void ARoomAtANegativePlaceIsOutsideTheMap()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        builder.AddRoom("Edge", 5, 5);
        RoomBuilder outside = builder.AddRoom("Outside", 5, 5, new VectorInt3(-1, 0, 8));

        LevelFinding finding = new PlacementCheck().Run(builder.Build()).Single();

        Assert.AreSame(outside.Room, finding.Room);
        Assert.AreEqual(LevelFindingSeverity.Warning, finding.Severity);
    }

    [TestMethod]
    [DataRow(Wolf, 4.5f, true)]
    [DataRow(PuzzleItem, 4.5f, true)]
    [DataRow(PuzzleItem, 4.1f, false, DisplayName = "In a niche at the face of the wall")]
    [DataRow(PuzzleItem, 3.5f, false, DisplayName = "In the room")]
    [DataRow(Door, 4.5f, false, DisplayName = "A door in the wall")]
    public void AnEnemyOrAnItemDeepInAWallIsAWarning(uint slot, float x, bool found)
    {
        LevelBuilder builder = Level(out RoomBuilder room);
        Place(room, new MoveableInstance { WadObjectId = new WadMoveableId(slot) }, x);

        LevelFinding[] findings = [.. new PlacementCheck().Run(builder.Build())];

        Assert.AreEqual(found ? 1 : 0, findings.Length);
        Assert.IsTrue(!found || findings[0] is { Severity: LevelFindingSeverity.Warning, Sector: { X: 4, Y: 2 } });
    }

    [TestMethod]
    public void ACameraInAWallIsInformation()
    {
        LevelBuilder builder = Level(out RoomBuilder room);
        Place(room, new CameraInstance(), 4.5f);
        Place(room, new CameraInstance(), 3.5f);

        LevelFinding finding = new PlacementCheck().Run(builder.Build()).Single();

        Assert.AreEqual(LevelFindingSeverity.Information, finding.Severity);
        StringAssert.Contains(finding.Message.ToString(), "The camera is inside a wall");
    }

    [TestMethod]
    public void ItemsOfAKindAtOnePlaceAreInformation_ButNotInASarcophagus()
    {
        LevelBuilder builder = Level(out RoomBuilder room);
        Place(room, new MoveableInstance { WadObjectId = new WadMoveableId(PuzzleItem) }, 2.5f);
        Place(room, new MoveableInstance { WadObjectId = new WadMoveableId(PuzzleItem) }, 2.5f);
        Place(room, new MoveableInstance { WadObjectId = new WadMoveableId(PuzzleItem) }, 2.7f);

        LevelFinding finding = new PlacementCheck().Run(builder.Build()).Single();

        Assert.AreEqual(LevelFindingSeverity.Information, finding.Severity);
        StringAssert.Contains(finding.Message.ToString(), "2 items");

        Place(room, new MoveableInstance { WadObjectId = new WadMoveableId(Sarcophagus) }, 2.5f);
        Assert.AreEqual(0, new PlacementCheck().Run(builder.Level).Count());
    }

    // A room of 8 by 5 sectors with a wall of one sector across it at x 4.
    private static LevelBuilder Level(out RoomBuilder room)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        room = builder.AddRoom("Hall", 8, 5);
        room.Walls(new RectangleInt2(4, 1, 4, 3));
        return builder;
    }

    private static void Place(RoomBuilder room, PositionBasedObjectInstance instance, float x)
    {
        instance.Position = new Vector3(x * 1024, 0, 2.5f * 1024);
        room.Add(instance);
    }
}
