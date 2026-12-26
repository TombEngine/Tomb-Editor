using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.Building;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.LevelData.Building;

/// <summary>
/// Stairs and slopes planned over an area rise the way they are asked to, are walked (or slid on) by Lara once written into the level, and are refused before
/// any change when they would break her movement limits or the height unit of the engine.
/// </summary>
[TestClass]
public class RampPlannerTests
{
    private const int Row = BuildingLevels.Row;

    private static readonly MovementProfile s_profile = MovementProfile.Default;

    [TestMethod]
    public void StairsOfOneClickPerRow_AreWalkedUpWithoutAClimb_AndEndAtTheRise()
    {
        (LevelBuilder builder, RoomBuilder hall) = BuildingLevels.Hall();
        Level level = builder.Build();
        var area = new RectangleInt2(4, 1, 7, 3);

        RampPlan plan = RampPlanner.Stairs(hall.Room, area, Direction.PositiveX, 1024, null, s_profile, Level.FullClickHeight);

        plan.Floor.ApplyTo(hall.Room);

        RouteResult route = BuildingLevels.Route(level, new RoomCell(hall.Room, 1, Row), new RoomCell(hall.Room, 7, Row));

        Assert.IsTrue(route.Found);
        Assert.IsTrue(route.Steps.All(step => step.Move.Kind == MoveKind.Walk), "Every step is walked.");
        Assert.AreEqual(1024, hall.Room.Sectors[7, Row].Floor.Max, "The top step is at the base plus the rise.");
        Assert.AreEqual(256, hall.Room.Sectors[4, Row].Floor.Max, "The first step is one step above the floor before it.");
        Assert.AreEqual(256, plan.RisePerRow);
        Assert.IsTrue(plan.Notes.Any(note => note.Contains("drop of 1024", StringComparison.Ordinal)), "The answer tells that the floor past the top is a drop.");
    }

    [TestMethod]
    public void ADiagonalWallInTheAreaIsRefused_AndTheMessageNamesTheWayToSlopeItsOpenHalf()
    {
        (LevelBuilder builder, RoomBuilder hall) = BuildingLevels.Hall();
        hall.DiagonalWall(5, 1, DiagonalSplit.XnZn).Walls(new RectangleInt2(8, 1, 8, 1));
        builder.Build();

        string diagonal = Refusal(new RectangleInt2(4, 1, 5, 2));
        string wall = Refusal(new RectangleInt2(8, 1, 9, 2));

        StringAssert.Contains(diagonal, "is a diagonal wall");
        StringAssert.Contains(diagonal, "geometry.raise");
        StringAssert.Contains(wall, "is a wall");
        Assert.IsFalse(wall.Contains("geometry.raise", StringComparison.Ordinal));

        string Refusal(RectangleInt2 area)
            => Assert.ThrowsException<BuildRefusedException>(() => RampPlanner.Stairs(hall.Room, area, Direction.PositiveX, 512, null, s_profile, Level.FullClickHeight)).Message;
    }

    [TestMethod]
    public void StairsRisingWest_StartAtTheEastEdgeOfTheArea()
    {
        (LevelBuilder builder, RoomBuilder hall) = BuildingLevels.Hall();
        Level level = builder.Build();
        var area = new RectangleInt2(4, 1, 7, 3);

        RampPlanner.Stairs(hall.Room, area, Direction.NegativeX, 1024, null, s_profile, Level.FullClickHeight).Floor.ApplyTo(hall.Room);

        RouteResult route = BuildingLevels.Route(level, new RoomCell(hall.Room, 10, Row), new RoomCell(hall.Room, 4, Row));

        Assert.IsTrue(route.Found);
        Assert.IsTrue(route.Steps.All(step => step.Move.Kind == MoveKind.Walk));
        Assert.AreEqual(1024, hall.Room.Sectors[4, Row].Floor.Min, "The west end is the top.");
        Assert.AreEqual(256, hall.Room.Sectors[7, Row].Floor.Min, "The east end is the first step.");
    }

    [TestMethod]
    public void StairsStartFromTheFloorBeforeThem_WhenNoBaseIsGiven()
    {
        (LevelBuilder builder, RoomBuilder hall) = BuildingLevels.Hall();

        hall.Floor(new RectangleInt2(1, 1, 3, 3), 512);
        builder.Build();

        RampPlan plan = RampPlanner.Stairs(hall.Room, new RectangleInt2(4, 1, 5, 3), Direction.PositiveX, 512, null, s_profile, Level.FullClickHeight);

        Assert.AreEqual(512, plan.Base);
        Assert.AreEqual(1024, plan.Top);
    }

    [TestMethod]
    public void StairsWhoseStepsWouldBeClimbs_AreRefused()
    {
        (_, RoomBuilder hall) = BuildingLevels.Hall();

        var refusal = Assert.ThrowsException<BuildRefusedException>(
            () => RampPlanner.Stairs(hall.Room, new RectangleInt2(4, 1, 7, 3), Direction.PositiveX, 2048, null, s_profile, Level.FullClickHeight));

        StringAssert.Contains(refusal.Message, "512 units high");
    }

    [TestMethod]
    public void ARiseThatIsNotWholeClicksPerStep_IsRefusedInAClassicEngine_AndTakenInTombEngine()
    {
        (_, RoomBuilder classic) = BuildingLevels.Hall();
        (_, RoomBuilder tombEngine) = BuildingLevels.Hall(TRVersion.Game.TombEngine);
        var area = new RectangleInt2(4, 1, 7, 3);

        _ = Assert.ThrowsException<BuildRefusedException>(
            () => RampPlanner.Stairs(classic.Room, area, Direction.PositiveX, 4 * 300, null, s_profile, EngineSpec.Of(TRVersion.Game.TR4).Sectors.HeightGrain));

        RampPlan plan = RampPlanner.Stairs(tombEngine.Room, area, Direction.PositiveX, 4 * 300, null, s_profile, EngineSpec.Of(TRVersion.Game.TombEngine).Sectors.HeightGrain);

        Assert.AreEqual(300, plan.RisePerRow);
    }

    [TestMethod]
    public void StairsUnderALowCeiling_AreRefusedBeforeAnythingChanges()
    {
        (_, RoomBuilder hall) = BuildingLevels.Hall(ceiling: 1024);
        var area = new RectangleInt2(4, 1, 7, 3);

        var refusal = Assert.ThrowsException<BuildRefusedException>(
            () => RampPlanner.Stairs(hall.Room, area, Direction.PositiveX, 1024, null, s_profile, Level.FullClickHeight));

        StringAssert.Contains(refusal.Message, "762");
        Assert.AreEqual(0, hall.Room.Sectors[4, Row].Floor.Max, "Nothing changed.");
    }

    [TestMethod]
    public void AnAreaWithAWall_IsRefused()
    {
        (_, RoomBuilder hall) = BuildingLevels.Hall();

        hall.Walls(new RectangleInt2(5, 2, 5, 2));

        var refusal = Assert.ThrowsException<BuildRefusedException>(
            () => RampPlanner.Stairs(hall.Room, new RectangleInt2(4, 1, 7, 3), Direction.PositiveX, 1024, null, s_profile, Level.FullClickHeight));

        StringAssert.Contains(refusal.Message, "(5, 2)");
    }

    [TestMethod]
    public void AWalkableSlope_IsWalkedUp_AndASteeperOneIsRefusedUnlessASlideIsAskedFor()
    {
        (LevelBuilder builder, RoomBuilder hall) = BuildingLevels.Hall();
        Level level = builder.Build();
        var area = new RectangleInt2(4, 1, 7, 3);

        RampPlan walkable = RampPlanner.Slope(hall.Room, area, Direction.PositiveZ, 768, slide: false, null, s_profile, Level.FullClickHeight);

        _ = Assert.ThrowsException<BuildRefusedException>(
            () => RampPlanner.Slope(hall.Room, area, Direction.PositiveX, 4096, slide: false, null, s_profile, Level.FullClickHeight));
        _ = Assert.ThrowsException<BuildRefusedException>(
            () => RampPlanner.Slope(hall.Room, area, Direction.PositiveX, 1024, slide: true, null, s_profile, Level.FullClickHeight));

        RampPlan slide = RampPlanner.Slope(hall.Room, new RectangleInt2(8, 1, 9, 3), Direction.PositiveX, 2048, slide: true, null, s_profile, Level.FullClickHeight);

        walkable.Floor.ApplyTo(hall.Room);
        slide.Floor.ApplyTo(hall.Room);

        MovementRules rules = BuildingLevels.RulesOf(level);

        Assert.IsFalse(SurfaceShape.CollisionFloor(hall.Room.Sectors[5, 2]).IsSteep(level.Settings.Engine.Sectors.SlideRule), "Lara walks the walkable slope.");
        Assert.IsTrue(SurfaceShape.CollisionFloor(hall.Room.Sectors[8, 2]).IsSteep(level.Settings.Engine.Sectors.SlideRule), "Lara slides on the slide.");
        Assert.AreEqual(768, hall.Room.Sectors[5, 3].Floor.XnZp, "The slope rising north is highest at the north edge of the area.");
        Assert.AreEqual(0, hall.Room.Sectors[5, 1].Floor.XnZn, "And lowest at its south edge.");
        Assert.IsTrue(rules.MovesToward(new RoomCell(hall.Room, 5, 1), Direction.PositiveZ).Any(move => move.Kind == MoveKind.Walk));
    }

    [TestMethod]
    public void StairsUnderACeilingPortal_AreRefusedWhereAStepWouldRiseIntoTheRoomAbove()
    {
        (_, _, Room pool) = SpatialLevels.BankAndPool();
        var area = new RectangleInt2(1, SpatialLevels.Row, 3, SpatialLevels.Row);

        var refusal = Assert.ThrowsException<BuildRefusedException>(
            () => RampPlanner.Stairs(pool, area, Direction.PositiveX, 768, 1792, s_profile, Level.FullClickHeight));
        RampPlan low = RampPlanner.Stairs(pool, area, Direction.PositiveX, 768, 1280, s_profile, Level.FullClickHeight);

        StringAssert.Contains(refusal.Message, "sector (2, 1)", "The first step is at the portal; the second rises above it.");
        StringAssert.Contains(refusal.Message, "ceiling portal");
        Assert.AreEqual(2048, low.Top);
    }

    [TestMethod]
    public void StairsFromABaseThatWouldReachIntoTheRoomBelow_AreRefused()
    {
        (LevelBuilder builder, RoomBuilder hall) = BuildingLevels.Hall();

        builder.AddRoom("Cellar", 6, 5, new VectorInt3(3, -2048, 0), ceiling: 2048);

        var refusal = Assert.ThrowsException<BuildRefusedException>(
            () => RampPlanner.Stairs(hall.Room, new RectangleInt2(5, 1, 6, 3), Direction.PositiveX, 512, -1024, s_profile, Level.FullClickHeight));

        StringAssert.Contains(refusal.Message, "stairs would reach into the space of room 1");
    }
}
