using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Placeables;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.Building;
using TombLib.LevelData.SectorEnums;
using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.LevelData.Building;

/// <summary>
/// A door closes a doorway, not a wall, and says when it closes the room beyond a portal too; a switch or a key hole needs a wall; trigger sectors must be free;
/// and the moveables must be of their kind by the catalogs.
/// </summary>
[TestClass]
public class DoorPlannerTests
{
    private static readonly MovementProfile s_profile = MovementProfile.Default;

    [TestMethod]
    public void ADoorInFrontOfAWallPortal_ClosesThePortalSector_AndADoorAgainstAWallIsRefused()
    {
        (MovementRules _, Room west, Room _) = SpatialLevels.TwoRooms();

        DoorPlan door = DoorPlanner.Door(west, new VectorInt2(6, 2), Direction.PositiveX, s_profile);

        Assert.AreEqual(new VectorInt2(7, 2), door.BlockedSector);
        Assert.IsTrue(door.BlockedIsPortal);

        var refusal = Assert.ThrowsException<BuildRefusedException>(() => DoorPlanner.Door(west, new VectorInt2(1, 2), Direction.NegativeX, s_profile));

        StringAssert.Contains(refusal.Message, "is a wall");
    }

    [TestMethod]
    public void ADoorTurnsTowardTheSectorItCloses_OnEachSide()
    {
        (_, RoomBuilder hall) = BuildingLevels.Hall();
        var sector = new VectorInt2(5, 2);

        // The engines close the sector that the rotation of the door points to (0 degrees: negative Z, 90: negative X, 180: positive Z, 270: positive X).
        var closed = new Dictionary<Direction, float>
        {
            [Direction.NegativeZ] = 0.0f,
            [Direction.NegativeX] = 90.0f,
            [Direction.PositiveZ] = 180.0f,
            [Direction.PositiveX] = 270.0f
        };

        foreach ((Direction side, float rotation) in closed)
        {
            DoorPlan door = DoorPlanner.Door(hall.Room, sector, side, s_profile);

            Assert.AreEqual(rotation, door.RotationY, side.ToString());
            Assert.AreEqual(sector + LevelSpace.OffsetOf(side), door.BlockedSector, side.ToString());
        }
    }

    [TestMethod]
    public void ASwitchNeedsAWallOnItsSide_AndATriggerSectorMustBeFree()
    {
        (_, RoomBuilder hall) = BuildingLevels.Hall();

        WallFixturePlan onWall = DoorPlanner.WallFixture(hall.Room, new VectorInt2(1, 2), Direction.NegativeX, "the switch");

        Assert.AreEqual(270.0f, onWall.RotationY, "Lara faces negative X to use it.");
        _ = Assert.ThrowsException<BuildRefusedException>(() => DoorPlanner.WallFixture(hall.Room, new VectorInt2(1, 2), Direction.PositiveX, "the switch"));

        hall.Add(new TriggerInstance(new RectangleInt2(3, 2, 3, 2)) { TriggerType = TriggerType.Trigger, TargetType = TriggerTargetType.FlipEffect, Target = new TriggerParameterUshort(1) });

        DoorPlanner.RequireFreeTriggerArea(hall.Room, new RectangleInt2(4, 1, 5, 3));
        _ = Assert.ThrowsException<BuildRefusedException>(() => DoorPlanner.RequireFreeTriggerArea(hall.Room, new RectangleInt2(2, 1, 4, 3)));
    }

    [TestMethod]
    public void AMoveableMustBeOfItsKindByTheCatalogs()
    {
        CatalogSetup.EnsureLoaded();

        uint door = Enumerable.Range(1, 1000).Select(static id => (uint)id).First(static id => PlaceableCategories.OfMoveable(TRVersion.Game.TR4, id) == PlaceableCategory.Door);

        DoorPlanner.RequireCategory(TRVersion.Game.TR4, door, "door", PlaceableCategory.Door);

        var refusal = Assert.ThrowsException<BuildRefusedException>(() => DoorPlanner.RequireCategory(TRVersion.Game.TR4, 0, "door", PlaceableCategory.Door));

        StringAssert.Contains(refusal.Message, "is no door");
    }

    [TestMethod]
    public void AFlipRoom_TakesNoDoor()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        Room hall = builder.AddRoom("Hall", 8, 8).Room;
        Room flipped = builder.AddFlipRoom(hall, 0).Room;

        var refusal = Assert.ThrowsException<BuildRefusedException>(() => DoorPlanner.Door(flipped, new VectorInt2(3, 3), Direction.PositiveX, s_profile));

        StringAssert.Contains(refusal.Message, "room 0");
    }
}
