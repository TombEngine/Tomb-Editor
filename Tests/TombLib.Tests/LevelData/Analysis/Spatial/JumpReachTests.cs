using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;
using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.LevelData.Analysis.Spatial;

/// <summary>
/// A running jump follows the builders' rules of thumb: Lara lands across two empty sectors, grabs the edge across three, and falls short across four;
/// the higher the far side is, the shorter the gap must be, and the sectors in between must be open.
/// </summary>
[TestClass]
public class JumpReachTests
{
    private const int Row = SpatialLevels.Row;
    private const int TakeOffX = 2;

    [TestMethod]
    [DataRow(1, JumpOutcome.Lands, 1.0f)]
    [DataRow(2, JumpOutcome.Lands, 0.0f)]
    [DataRow(3, JumpOutcome.NeedsGrab, 0.0f)]
    [DataRow(4, JumpOutcome.CannotReach, -1.0f)]
    public void AGapOfEmptySectorsIsLandedGrabbedOrMissed(int gap, JumpOutcome expected, float margin)
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room.Floor(new RectangleInt2(TakeOffX + 1, Row, TakeOffX + gap, Row), -2048));

        JumpResult jump = Judge(rules, corridor, gap);

        Assert.AreEqual(expected, jump.Outcome);
        Assert.AreEqual(gap, jump.Gap, 1e-4f);
        Assert.AreEqual(margin, jump.GapMargin, 0.2f, "A floor as high as the take-off may be a little farther away than one that is a click higher.");
        Assert.AreEqual(0.0f, jump.Rise);
    }

    [TestMethod]
    [DataRow(3, 1, JumpOutcome.NeedsGrab, JumpObstacle.None)]
    [DataRow(3, 2, JumpOutcome.CannotReach, JumpObstacle.TooFar)]
    [DataRow(2, 1, JumpOutcome.Lands, JumpObstacle.None)]
    [DataRow(2, 4, JumpOutcome.NeedsGrab, JumpObstacle.None)]
    [DataRow(2, 5, JumpOutcome.CannotReach, JumpObstacle.TooHigh)]
    [DataRow(4, -4, JumpOutcome.CannotReach, JumpObstacle.TooFar)]
    [DataRow(4, -10, JumpOutcome.Lands, JumpObstacle.None)]
    [DataRow(3, -4, JumpOutcome.Lands, JumpObstacle.None)]
    public void TheGapAndTheHeightOfTheFarSideCountTogether(int gap, int clicks, JumpOutcome expected, JumpObstacle obstacle)
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room
            .Floor(new RectangleInt2(TakeOffX + 1, Row, 10, Row), clicks * 256)
            .Floor(new RectangleInt2(TakeOffX + 1, Row, TakeOffX + gap, Row), -8192));

        JumpResult jump = Judge(rules, corridor, gap);

        Assert.AreEqual(expected, jump.Outcome);
        Assert.AreEqual(obstacle, jump.Obstacle);
    }

    [TestMethod]
    public void TheGapOfThePageIsTheOneToAnEdgeOneClickHigher_AndMovesAllTheOthers()
    {
        var limits = new JumpLimits(MovementProfile.Default);
        var shorter = new JumpLimits(MovementProfile.Default with { GrabGap = 2.5f, LandingGap = 1.0f });

        Assert.AreEqual(3.0f, limits.Grab(256)!.Value, 1e-4f);
        Assert.AreEqual(2.0f, limits.Landing(256)!.Value, 1e-4f);
        Assert.IsNull(limits.Landing(257), "The rise that she lands on is a value of its own.");
        Assert.IsNull(limits.Grab(-1024), "She falls too fast to grab it.");

        foreach (int rise in new[] { 1024, 512, 0, -1024, -2560 })
            Assert.AreEqual(limits.Reach(rise)!.Value - 0.5f, shorter.Reach(rise)!.Value, 1e-4f);

        Assert.AreEqual(limits.Landing(0)!.Value - 1.0f, shorter.Landing(0)!.Value, 1e-4f);
        Assert.IsTrue(limits.Longest > 4.0f && limits.Longest < 5.0f);
    }

    [TestMethod]
    [DataRow(1, 2, true)]
    [DataRow(2, 1, true)]
    [DataRow(1, 1, false)]
    public void AJumpAcrossACornerPassesOnEitherSideOfIt(int wallX, int wallZ, bool expected)
    {
        // Two towers that touch at a corner, with a wall on one side of the corner or on both.
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 4, 4).Floor(new RectangleInt2(1, 1, 2, 2), -4096).Floor(new RectangleInt2(1, 1, 1, 1), 0).Floor(new RectangleInt2(2, 2, 2, 2), 0);

        if (wallX == wallZ)
            hall.Walls(new RectangleInt2(1, 2, 1, 2)).Walls(new RectangleInt2(2, 1, 2, 1));
        else
            hall.Walls(new RectangleInt2(wallX, wallZ, wallX, wallZ));

        var rules = new MovementRules(new LevelSpace(builder.Build()), MovementProfile.Default);
        JumpResult jump = JumpReach.Judge(rules, new RoomCell(hall.Room, 1, 1), new VectorInt2(2, 2));

        Assert.AreEqual(expected ? JumpOutcome.Lands : JumpOutcome.CannotReach, jump.Outcome);
    }

    [TestMethod]
    [DataRow(256, JumpOutcome.Lands, JumpObstacle.None)]
    [DataRow(512, JumpOutcome.NeedsGrab, JumpObstacle.None)]
    [DataRow(1024, JumpOutcome.NeedsGrab, JumpObstacle.None)]
    [DataRow(1280, JumpOutcome.CannotReach, JumpObstacle.TooHigh)]
    public void AHigherFarSideIsLandedOnOrGrabbed_UpToTheRiseOfTheRule(int rise, JumpOutcome expected, JumpObstacle obstacle)
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room
            .Floor(new RectangleInt2(TakeOffX + 1, Row, TakeOffX + 2, Row), -2048)
            .Floor(new RectangleInt2(TakeOffX + 3, Row, 10, Row), rise));

        JumpResult jump = Judge(rules, corridor, 2);

        Assert.AreEqual(expected, jump.Outcome);
        Assert.AreEqual(obstacle, jump.Obstacle);
        Assert.AreEqual(rise, jump.Rise);
    }

    [TestMethod]
    public void AFloorBetweenThatIsHigherThanTheTakeOffBlocksTheJump()
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room
            .Floor(new RectangleInt2(TakeOffX + 1, Row, TakeOffX + 2, Row), -2048)
            .Floor(new RectangleInt2(TakeOffX + 2, Row, TakeOffX + 2, Row), 1024));

        JumpResult jump = Judge(rules, corridor, 2);

        Assert.AreEqual(JumpOutcome.CannotReach, jump.Outcome);
        Assert.AreEqual(JumpObstacle.Obstacle, jump.Obstacle);
        Assert.AreEqual(new RoomCell(corridor, TakeOffX + 2, Row), jump.BlockedAt);
    }

    [TestMethod]
    [DataRow(4, 1, JumpOutcome.Lands)]
    [DataRow(4, 2, JumpOutcome.CannotReach)]
    [DataRow(5, 2, JumpOutcome.Lands)]
    [DataRow(5, 3, JumpOutcome.CannotReach)]
    [DataRow(6, 2, JumpOutcome.Lands)]
    [DataRow(6, 3, JumpOutcome.NeedsGrab)]
    public void ACeilingThatLaraHitsAsSheRisesCutsTheJumpShort(int ceilingClicks, int gap, JumpOutcome expected)
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room
            .Floor(new RectangleInt2(TakeOffX + 1, Row, TakeOffX + gap, Row), -2048)
            .Ceiling(new RectangleInt2(1, Row, 10, Row), ceilingClicks * 256));

        JumpResult jump = Judge(rules, corridor, gap);

        Assert.AreEqual(expected, jump.Outcome);
        Assert.AreEqual(expected == JumpOutcome.CannotReach ? JumpObstacle.LowCeiling : JumpObstacle.None, jump.Obstacle);
        Assert.AreEqual(expected == JumpOutcome.CannotReach, jump.BlockedAt is not null);
        Assert.IsNotNull(jump.Target, "The jump comes to the gap; it only falls short.");
    }

    [TestMethod]
    [DataRow(-3, JumpOutcome.Lands, false)]
    [DataRow(-4, JumpOutcome.Lands, false)]
    [DataRow(-12, JumpOutcome.Lands, true)]
    [DataRow(1, JumpOutcome.CannotReach, false)]
    public void ALowerTargetIsReachedUnderACeilingThatCutsOnlyTheFlightToTheEdgeShort(int riseClicks, JumpOutcome expected, bool hurts)
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room
            .Floor(new RectangleInt2(TakeOffX + 1, Row, TakeOffX + 3, Row), -8192)
            .Floor(new RectangleInt2(TakeOffX + 4, Row, 10, Row), riseClicks * 256)
            .Ceiling(new RectangleInt2(1, Row, 10, Row), 6 * 256));

        JumpResult jump = Judge(rules, corridor, 3);

        Assert.AreEqual(expected, jump.Outcome);
        Assert.AreEqual(hurts, jump.Hurts);
    }

    [TestMethod]
    [DataRow(1024, 0, JumpOutcome.CannotReach, JumpObstacle.NoEdge)]
    [DataRow(768, 0, JumpOutcome.CannotReach, JumpObstacle.NoEdge)]
    [DataRow(1024, -1024, JumpOutcome.NeedsGrab, JumpObstacle.None)]
    [DataRow(-1024, 0, JumpOutcome.NeedsGrab, JumpObstacle.None)]
    public void TheEdgeIsWhereTheFloorInFrontMeetsTheTarget_SoTheTopOfASlopeIsNone(int rise, int top, JumpOutcome expected, JumpObstacle obstacle)
    {
        // Two empty sectors, a slope, then the far side; the last case falls toward the far side.
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room
            .Floor(new RectangleInt2(TakeOffX + 1, Row, TakeOffX + 2, Row), -2048)
            .FloorSlope(new RectangleInt2(TakeOffX + 3, Row, TakeOffX + 3, Row), Direction.PositiveX, rise, rise > 0 ? top - rise : top));

        JumpResult jump = Judge(rules, corridor, 3);

        Assert.AreEqual(expected, jump.Outcome);
        Assert.AreEqual(obstacle, jump.Obstacle);
        Assert.AreEqual(new RoomCell(corridor, TakeOffX + 3, Row), jump.Front);
    }

    [TestMethod]
    public void ASlopeThatLaraSlidesOnIsJumpedFromOnlyDownward()
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room
            .Floor(new RectangleInt2(1, Row, 10, Row), -2048)
            .Floor(new RectangleInt2(2, Row, 2, Row), 0)
            .FloorSlope(new RectangleInt2(4, Row, 4, Row), Direction.PositiveX, 1024, -1024)
            .Floor(new RectangleInt2(6, Row, 6, Row), 0));

        var slope = new RoomCell(corridor, 4, Row);

        Assert.AreEqual(JumpObstacle.Slope, JumpReach.Judge(rules, slope, slope.WorldSector + new VectorInt2(2, 0)).Obstacle);
        Assert.AreNotEqual(JumpObstacle.Slope, JumpReach.Judge(rules, slope, slope.WorldSector + new VectorInt2(-2, 0)).Obstacle);
    }

    [TestMethod]
    [DataRow(Direction.PositiveZ, 1024.0f)]
    [DataRow(Direction.PositiveX, 0.0f)]
    public void TheEdgeOfATargetRisesFromSideToSide(Direction rising, float expected)
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room
            .Floor(new RectangleInt2(TakeOffX + 1, Row, TakeOffX + 2, Row), -2048)
            .FloorSlope(new RectangleInt2(TakeOffX + 3, Row, TakeOffX + 3, Row), rising, 1024, -512));

        Assert.AreEqual(expected, JumpReach.EdgeRise(Judge(rules, corridor, 2)));
    }

    [TestMethod]
    public void ALowCeilingOverTheFarSideOnlyLeavesTheJumpAsItIs()
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room
            .Floor(new RectangleInt2(TakeOffX + 1, Row, TakeOffX + 2, Row), -2048)
            .Ceiling(new RectangleInt2(TakeOffX + 3, Row, 10, Row), 1024));

        Assert.AreEqual(JumpOutcome.Lands, Judge(rules, corridor, 2).Outcome);
    }

    [TestMethod]
    public void TheGapOfADiagonalJumpIsMeasuredAlongItsLine()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 8, 6);
        hall.Floor(new RectangleInt2(2, 1, 3, 4), -2048);
        var rules = new MovementRules(new LevelSpace(builder.Build()), MovementProfile.Default);

        var takeOff = new RoomCell(hall.Room, 1, 1);
        JumpResult jump = JumpReach.Judge(rules, takeOff, takeOff.WorldSector + new VectorInt2(3, 1));

        // From the middle of one sector to the middle of the other is the square root of 10 sectors; a third of it is inside the two end sectors.
        Assert.AreEqual(MathF.Sqrt(10.0f) * 2.0f / 3.0f, jump.Gap, 1e-4f);
        Assert.AreEqual(JumpOutcome.Lands, jump.Outcome);
    }

    [TestMethod]
    public void ThePathOfALineVisitsEverySectorItCrosses()
    {
        CollectionAssert.AreEqual(
            new[] { Direction.PositiveX, Direction.PositiveX, Direction.PositiveZ, Direction.PositiveX },
            JumpReach.Path(new VectorInt2(3, 1)).ToArray());

        CollectionAssert.AreEqual(new[] { Direction.NegativeZ, Direction.NegativeZ }, JumpReach.Path(new VectorInt2(0, -2)).ToArray());

        CollectionAssert.AreEqual(new[] { Direction.PositiveX, Direction.PositiveZ }, JumpReach.Path(new VectorInt2(1, 1)).ToArray());
        CollectionAssert.AreEqual(new[] { Direction.PositiveZ, Direction.PositiveX }, JumpReach.Path(new VectorInt2(1, 1), zFirst: true).ToArray());
    }

    private static JumpResult Judge(MovementRules rules, Room corridor, int gap)
    {
        var takeOff = new RoomCell(corridor, TakeOffX, Row);

        return JumpReach.Judge(rules, takeOff, takeOff.WorldSector + new VectorInt2(gap + 1, 0));
    }
}
