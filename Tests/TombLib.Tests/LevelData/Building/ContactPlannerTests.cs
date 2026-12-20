using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.Building;
using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.LevelData.Building;

/// <summary>
/// The portal between two rooms that touch is planned where they touch, side by side or one over the other, so Lara gets from one room to the other once it
/// is added; rooms that do not touch and sectors that have a portal already are refused.
/// </summary>
[TestClass]
public class ContactPlannerTests
{
    private static readonly MovementProfile s_profile = MovementProfile.Default;

    [TestMethod]
    public void RoomsSideBySide_GetAWallPortalOverTheRowsTheyShare_AndLaraWalksThrough()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        Room west = builder.AddRoom("West", 8, 5).Room;
        Room east = builder.AddRoom("East", 8, 6, new VectorInt3(6, 0, 1)).Room;

        ContactPlan plan = ContactPlanner.Plan(west, east, null, s_profile);

        Assert.AreEqual(PortalDirection.WallPositiveX, plan.Direction);
        Assert.AreEqual(new RectangleInt2(7, 2, 7, 3), plan.Area, "Only the open rows of both rooms.");
        Assert.AreEqual(new RectangleInt2(0, 1, 0, 2), plan.OppositeArea);

        west.AddObject(builder.Level, new PortalInstance(plan.Area, plan.Direction, east));

        Assert.IsTrue(BuildingLevels.Route(builder.Build(), new RoomCell(west, 2, 2), new RoomCell(east, 5, 2)).Found);
    }

    [TestMethod]
    public void ARoomOverAnother_GetsAFloorPortal_AndAGapBetweenThemIsTold()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder upper = builder.AddRoom("Upper", 6, 6, new VectorInt3(0, 2048, 0));
        Room lower = builder.AddRoom("Lower", 6, 6, new VectorInt3(2, 0, 2), ceiling: 2048).Room;

        ContactPlan flush = ContactPlanner.Plan(upper.Room, lower, null, s_profile);

        Assert.AreEqual(PortalDirection.Floor, flush.Direction);
        Assert.AreEqual(new RectangleInt2(3, 3, 4, 4), flush.Area);
        Assert.AreEqual(0, flush.OpeningHighest);
        Assert.AreEqual(PortalDirection.Ceiling, ContactPlanner.Plan(lower, upper.Room, null, s_profile).Direction, "From the lower room it is a ceiling portal.");

        upper.Floor(new RectangleInt2(4, 4, 4, 4), 256);

        ContactPlan gap = ContactPlanner.Plan(upper.Room, lower, null, s_profile);

        Assert.AreEqual(256, gap.OpeningHighest);
        Assert.IsTrue(gap.Notes.Count > 0);
    }

    [TestMethod]
    public void RoomsThatDoNotTouch_AndSectorsWithAPortal_AreRefused()
    {
        (MovementRules _, Room west, Room east) = SpatialLevels.TwoRooms();
        Room far = new LevelBuilder(TRVersion.Game.TR4).AddRoom("Far", 5, 5, new VectorInt3(40, 0, 40)).Room;

        var taken = Assert.ThrowsException<BuildRefusedException>(() => ContactPlanner.Plan(west, east, null, s_profile));

        StringAssert.Contains(taken.Message, "has a portal there already");

        var apart = Assert.ThrowsException<BuildRefusedException>(() => ContactPlanner.Plan(west, far, null, s_profile));

        StringAssert.Contains(apart.Message, "build.corridor");
    }
}
