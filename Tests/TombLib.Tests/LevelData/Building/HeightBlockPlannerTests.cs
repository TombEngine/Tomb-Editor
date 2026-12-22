using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.Building;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.LevelData.Building;

/// <summary>
/// Pits and ledges are measured from the floor around them, tell what they are for Lara (a climb, a drop that hurts, a crawl), and are refused before any
/// change when Lara could not get out or up as asked, when the ceiling is too low, or when a pit would reach into the room below.
/// </summary>
[TestClass]
public class HeightBlockPlannerTests
{
    private const int Row = BuildingLevels.Row;

    private static readonly MovementProfile s_profile = MovementProfile.Default;

    [TestMethod]
    public void APitOfSevenClicks_CanBeClimbedOutOf_AndLaraFindsTheWayOut()
    {
        (LevelBuilder builder, RoomBuilder hall) = BuildingLevels.Hall();
        Level level = builder.Build();

        PitPlan plan = HeightBlockPlanner.Pit(hall.Room, new RectangleInt2(5, 1, 6, 3), 7 * 256, deadly: false, escapable: true, s_profile, Level.FullClickHeight);

        plan.Floor.ApplyTo(hall.Room);

        Assert.AreEqual(-1792, plan.Bottom);
        Assert.IsTrue(plan.CanClimbOut);
        Assert.IsFalse(plan.FallHurts);
        Assert.IsTrue(BuildingLevels.Route(level, new RoomCell(hall.Room, 5, Row), new RoomCell(hall.Room, 10, Row)).Found, "Lara climbs out of the pit.");
    }

    [TestMethod]
    public void ADeepPitThatMustBeEscapable_IsRefused_AndADeadlyOneGetsTheDeathFlag()
    {
        (_, RoomBuilder hall) = BuildingLevels.Hall();
        var area = new RectangleInt2(5, 1, 6, 3);

        _ = Assert.ThrowsException<BuildRefusedException>(() => HeightBlockPlanner.Pit(hall.Room, area, 12 * 256, deadly: false, escapable: true, s_profile, Level.FullClickHeight));

        PitPlan deadly = HeightBlockPlanner.Pit(hall.Room, area, 12 * 256, deadly: true, escapable: false, s_profile, Level.FullClickHeight);

        deadly.Floor.ApplyTo(hall.Room);

        Assert.IsFalse(deadly.CanClimbOut);
        Assert.IsTrue(deadly.FallHurts, "A fall of twelve clicks hurts.");
        Assert.IsTrue(hall.Room.Sectors[5, Row].HasFlag(SectorFlags.DeathFire));
        Assert.IsFalse(hall.Room.Sectors[4, Row].HasFlag(SectorFlags.DeathFire), "Only the bottom kills.");
    }

    [TestMethod]
    public void APitOverASectorWithAnExtraFloorSplit_KeepsTheSplitAtOrBelowItsBottom()
    {
        (_, RoomBuilder hall) = BuildingLevels.Hall();
        Sector sector = hall.Room.Sectors[5, Row];

        sector.ExtraFloorSplits.Add(new SectorSplit(-256));

        PitPlan plan = HeightBlockPlanner.Pit(hall.Room, new RectangleInt2(5, 1, 6, 3), 7 * 256, deadly: false, escapable: true, s_profile, Level.FullClickHeight);

        plan.Floor.ApplyTo(hall.Room);

        Assert.AreEqual(plan.Bottom, sector.Floor.Max);
        Assert.IsTrue(sector.ExtraFloorSplits[0].Max <= plan.Bottom, "An extra floor split never stands above the floor.");
    }

    [TestMethod]
    public void APitThatWouldReachIntoTheRoomBelow_IsRefused()
    {
        (LevelBuilder builder, RoomBuilder hall) = BuildingLevels.Hall();

        builder.AddRoom("Cellar", 6, 5, new VectorInt3(3, -2048, 0), ceiling: 2048);

        var refusal = Assert.ThrowsException<BuildRefusedException>(
            () => HeightBlockPlanner.Pit(hall.Room, new RectangleInt2(5, 1, 6, 3), 512, deadly: false, escapable: false, s_profile, Level.FullClickHeight));

        StringAssert.Contains(refusal.Message, "room 1");
    }

    [TestMethod]
    public void ALedgeOfSevenClicksIsClimbed_AndAHigherOneIsRefusedUnlessItNeedNotBeReached()
    {
        (LevelBuilder builder, RoomBuilder hall) = BuildingLevels.Hall();
        Level level = builder.Build();
        var area = new RectangleInt2(8, 1, 12, 3);

        _ = Assert.ThrowsException<BuildRefusedException>(() => HeightBlockPlanner.Ledge(hall.Room, area, 8 * 256, reachable: true, s_profile, Level.FullClickHeight));

        LedgePlan high = HeightBlockPlanner.Ledge(hall.Room, area, 8 * 256, reachable: false, s_profile, Level.FullClickHeight);
        LedgePlan climbable = HeightBlockPlanner.Ledge(hall.Room, area, 7 * 256, reachable: true, s_profile, Level.FullClickHeight);

        Assert.AreEqual(FloorChange.TooHigh, high.GetUp);
        Assert.AreEqual(FloorChange.Climb, climbable.GetUp);

        climbable.Floor.ApplyTo(hall.Room);

        RouteResult route = BuildingLevels.Route(level, new RoomCell(hall.Room, 1, Row), new RoomCell(hall.Room, 10, Row));

        Assert.IsTrue(route.Found);
        Assert.AreEqual(1, route.Steps.Count(step => step.Move.Kind == MoveKind.Climb));
    }

    [TestMethod]
    public void ALedgeUnderALowCeiling_IsACrawlWhereLaraCrawls_AndRefusedWhereSheCannot()
    {
        (_, RoomBuilder tr4) = BuildingLevels.Hall(TRVersion.Game.TR4, ceiling: 1024);
        (_, RoomBuilder tr2) = BuildingLevels.Hall(TRVersion.Game.TR2, ceiling: 1024);
        var area = new RectangleInt2(8, 1, 12, 3);

        LedgePlan crawl = HeightBlockPlanner.Ledge(tr4.Room, area, 512, reachable: true, MovementProfile.Default.ForGame(TRVersion.Game.TR4), Level.FullClickHeight);

        Assert.IsTrue(crawl.Crawl);
        Assert.AreEqual(512, crawl.Clearance);

        var refusal = Assert.ThrowsException<BuildRefusedException>(
            () => HeightBlockPlanner.Ledge(tr2.Room, area, 512, reachable: true, MovementProfile.Default.ForGame(TRVersion.Game.TR2), Level.FullClickHeight));

        StringAssert.Contains(refusal.Message, "to stand");
    }

    [TestMethod]
    public void ALedgeUnderACeilingPortal_IsRefusedAboveThePortal_AndPlannedUpToIt()
    {
        // The pool lies eight clicks below the bank: its ceiling portal into the bank is 2048 above its floor.
        (_, _, Room pool) = SpatialLevels.BankAndPool();
        var area = new RectangleInt2(2, SpatialLevels.Row, 2, SpatialLevels.Row);

        var refusal = Assert.ThrowsException<BuildRefusedException>(
            () => HeightBlockPlanner.Ledge(pool, area, 3072, reachable: false, s_profile, Level.FullClickHeight));
        LedgePlan below = HeightBlockPlanner.Ledge(pool, area, 1024, reachable: false, s_profile, Level.FullClickHeight);

        StringAssert.Contains(refusal.Message, "ceiling portal");
        StringAssert.Contains(refusal.Message, "1024 units above");
        Assert.AreEqual(0, pool.Sectors[2, SpatialLevels.Row].Floor.Max, "A refusal changes nothing.");
        Assert.AreEqual(1024, below.Top);

        below.Floor.ApplyTo(pool);

        Assert.AreEqual(1024, pool.Sectors[2, SpatialLevels.Row].Floor.Max, "A top below the portal is built as planned.");
    }
}
