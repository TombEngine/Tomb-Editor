using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;
using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.LevelData.Analysis.Spatial;

/// <summary>
/// The moves of Lara between neighbouring sectors follow the engine limits of the profile: steps are walked, ledges up to seven clicks climbed, falls up
/// to ten clicks dropped, low rooms crawled where the engine has crawling, and water entered and left.
/// </summary>
[TestClass]
public class MovementRulesTests
{
    private const int Row = SpatialLevels.Row;

    [TestMethod]
    [DataRow(256, MoveKind.Walk)]
    [DataRow(-256, MoveKind.Walk)]
    [DataRow(512, MoveKind.Climb)]
    [DataRow(1792, MoveKind.Climb)]
    [DataRow(2048, MoveKind.TooHigh)]
    [DataRow(-2560, MoveKind.Drop)]
    [DataRow(-2816, MoveKind.Fall)]
    public void AChangeOfFloorHeightIsWalkedClimbedOrDropped_ByTheEngineLimits(int height, MoveKind expected)
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room.Floor(new RectangleInt2(3, Row, 10, Row), height));

        Move move = rules.BestToward(new RoomCell(corridor, 2, Row), Direction.PositiveX);

        Assert.AreEqual(expected, move.Kind);
        Assert.AreEqual(height, move.Rise);
        Assert.AreEqual(new RoomCell(corridor, 3, Row), move.To);
    }

    [TestMethod]
    public void AClimbableWallTakesLaraHigherThanSheClimbs_AndDownLongerThanSheDrops()
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room
            .Floor(new RectangleInt2(3, Row, 10, Row), 2048)
            .Flags(new RectangleInt2(2, Row, 2, Row), SectorFlags.ClimbPositiveX));

        Assert.AreEqual(MoveKind.Ladder, rules.BestToward(new RoomCell(corridor, 2, Row), Direction.PositiveX).Kind);
        Assert.AreEqual(MoveKind.Drop, rules.BestToward(new RoomCell(corridor, 3, Row), Direction.NegativeX).Kind, "A drop of eight clicks needs no ladder.");
    }

    [TestMethod]
    public void ARoomOfTwoClicksIsCrawled_WhereTheEngineHasCrawling()
    {
        static void LowCeiling(RoomBuilder room)
            => room.Ceiling(new RectangleInt2(3, Row, 10, Row), 512);

        (MovementRules tr4, Room tr4Corridor) = SpatialLevels.Corridor(LowCeiling, TRVersion.Game.TR4);
        (MovementRules tr2, Room tr2Corridor) = SpatialLevels.Corridor(LowCeiling, TRVersion.Game.TR2);

        Assert.AreEqual(MoveKind.Crawl, tr4.BestToward(new RoomCell(tr4Corridor, 2, Row), Direction.PositiveX).Kind);
        Assert.AreEqual(MoveKind.TooLow, tr2.BestToward(new RoomCell(tr2Corridor, 2, Row), Direction.PositiveX).Kind);
    }

    [TestMethod]
    public void ALedgeAboveTheCeilingOverLaraCannotBeClimbed()
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room
            .Ceiling(new RectangleInt2(1, Row, 2, Row), 1024)
            .Floor(new RectangleInt2(3, Row, 10, Row), 1536));

        Assert.AreEqual(MoveKind.TooLow, rules.BestToward(new RoomCell(corridor, 2, Row), Direction.PositiveX).Kind);
    }

    [TestMethod]
    public void LaraCannotGoUpFromASlopeSheSlidesOn_ButSlidesDownIt()
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room
            .FloorSlope(new RectangleInt2(2, Row, 2, Row), Direction.PositiveX, 768)
            .Floor(new RectangleInt2(3, Row, 10, Row), 1024));

        var slope = new RoomCell(corridor, 2, Row);

        Assert.AreEqual(MoveKind.Slope, rules.BestToward(slope, Direction.PositiveX).Kind);
        Assert.AreEqual(MoveKind.Walk, rules.BestToward(slope, Direction.NegativeX).Kind);
    }

    [TestMethod]
    [DataRow(768, false, false, MoveKind.Slope)]
    [DataRow(512, false, false, MoveKind.Walk)]
    [DataRow(768, true, false, MoveKind.Walk)]
    [DataRow(768, false, true, MoveKind.Walk)]
    public void LaraCannotCrossTheUpperSideOfASlopeSheSlidesOn(int rise, bool inQuicksand, bool withFlatUpperHalf, MoveKind expected)
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room
            .FloorSlope(new RectangleInt2(2, Row, 2, Row), Direction.PositiveX, rise)
            .Floor(new RectangleInt2(3, Row, 10, Row), rise));

        if (inQuicksand)
            corridor.Properties.Type = RoomType.Quicksand;

        // The half at the upper side is flat, and only the other one is steep.
        if (withFlatUpperHalf)
            corridor.Sectors[2, Row].Floor.XnZn = corridor.Sectors[2, Row].Floor.XpZp;

        Assert.AreEqual(expected, rules.BestToward(new RoomCell(corridor, 2, Row), Direction.PositiveX).Kind);
    }

    [TestMethod]
    public void ADeadlyFloorIsNeverSteppedOn()
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room.Flags(new RectangleInt2(3, Row, 3, Row), SectorFlags.DeathLava));

        Assert.AreEqual(MoveKind.Deadly, rules.BestToward(new RoomCell(corridor, 2, Row), Direction.PositiveX).Kind);
    }

    [TestMethod]
    public void LaraWalksThroughAWallPortalIntoTheNextRoom()
    {
        (MovementRules rules, Room west, Room east) = SpatialLevels.TwoRooms();

        Move move = rules.BestToward(new RoomCell(west, 6, 2), Direction.PositiveX);

        Assert.AreEqual(MoveKind.Walk, move.Kind);
        Assert.AreEqual(new RoomCell(east, 1, 2), move.To);
        Assert.AreEqual(MoveKind.Wall, rules.BestToward(new RoomCell(west, 6, 3), Direction.PositiveZ).Kind, "Beside the portal the border is a wall.");
    }

    [TestMethod]
    [DataRow(255, MoveKind.TooLow)]
    [DataRow(256, MoveKind.Swim)]
    [DataRow(320, MoveKind.Swim)]
    public void LaraSwimsThroughAnOpeningOfOneClick(int opening, MoveKind expected)
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room =>
        {
            room.Room.Properties.Type = RoomType.Water;
            room.Floor(new RectangleInt2(3, Row, 3, Row), 768);
            room.Ceiling(new RectangleInt2(3, Row, 3, Row), 768 + opening);
        });

        Assert.AreEqual(expected, rules.BestToward(new RoomCell(corridor, 2, Row), Direction.PositiveX).Kind);
    }

    [TestMethod]
    public void WaterIsEnteredFromTheBank_AndLeftOntoIt()
    {
        (MovementRules rules, Room bank, Room pool) = SpatialLevels.BankAndPool();

        Move dive = rules.BestToward(new RoomCell(bank, 3, Row), Direction.PositiveX);

        Assert.AreEqual(MoveKind.EnterWater, dive.Kind);
        Assert.AreEqual(new RoomCell(pool, 1, Row), dive.To, "Lara falls through the floor portal into the water.");

        IReadOnlyList<Move> moves = rules.MovesToward(new RoomCell(pool, 1, Row), Direction.NegativeX);

        Assert.AreEqual(1, moves.Count);
        Assert.AreEqual(MoveKind.LeaveWater, moves[0].Kind);
        Assert.AreEqual(new RoomCell(bank, 3, Row), moves[0].To);
        Assert.AreEqual(0.0f, moves[0].Rise, "The bank is level with the surface.");
        Assert.AreEqual(MoveKind.Swim, rules.BestToward(new RoomCell(pool, 1, Row), Direction.PositiveX).Kind);
    }

    [TestMethod]
    public void TheSectorReportGivesTheRoomAndTheMovesOfEverySide()
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room
            .Floor(new RectangleInt2(3, Row, 10, Row), 512)
            .Ceiling(new RectangleInt2(2, Row, 2, Row), 2048));

        SectorReport report = SectorReport.Read(rules, new RoomCell(corridor, 2, Row));

        Assert.AreEqual(2048.0f, report.Clearance);
        Assert.AreEqual(Stance.Stands, report.Stance);
        Assert.AreEqual(4, report.Sides.Count);
        Assert.AreEqual(MoveKind.Wall, report.Sides[0].Kind, "+Z is the border wall.");
        Assert.AreEqual(MoveKind.Climb, report.Sides[1].Kind, "+X is a ledge of two clicks.");
        Assert.AreEqual(MoveKind.Walk, report.Sides[3].Kind, "-X is level.");
    }

    [TestMethod]
    public void TheSectorReportGivesADetachedStepHalfInWorldHeights_AndOnlyThen()
    {
        const int Click = Level.FullClickHeight;

        // A diagonal step on the floor at sector 2: the main half at 0 with the apex (the corner of the higher X and lower Z) at 0, and the step half at -1
        // click at its diagonal corner of the lower X and -4 at the one of the higher X, steep enough to slide on although the main half is level.
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room
            .FloorCorners(2, Row, 0, 0, 0, 0, DiagonalSplit.XnZp)
            .StepHalf(2, Row, floor: true, -Click, -4 * Click)
            .FloorCorners(3, Row, 0, 0, 0, 0, DiagonalSplit.XnZp));

        SectorReport detached = SectorReport.Read(rules, new RoomCell(corridor, 2, Row));
        SectorReport joined = SectorReport.Read(rules, new RoomCell(corridor, 3, Row));

        Assert.AreEqual(new StepHalfHeights(corridor.Position.Y - Click, corridor.Position.Y - 4 * Click), detached.FloorStepHalf);
        Assert.AreEqual(corridor.Position.Y - 4 * Click, detached.FloorLowest, "The lowest corner of the floor is a corner of the step half.");
        Assert.IsTrue(detached.Slope, "The step half tilts by four clicks.");
        Assert.IsNull(detached.CeilingStepHalf);

        Assert.IsNull(joined.FloorStepHalf, "A step half that is not detached is flat at its apex and is not reported.");
        Assert.IsFalse(joined.Slope);
    }
}
