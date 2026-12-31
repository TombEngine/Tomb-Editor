using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Tests.LevelData.Analysis.Checks;

/// <summary>The check for diagonal steps that the collision of an engine does not hold as they are drawn.</summary>
[TestClass]
public class DiagonalStepsCheckTests
{
    private const int Click = 256;

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, "(2, 2) floor, (3, 3) ceiling, (4, 4) floor has a tilted step half or a main half that slopes along the diagonal. TR1 writes one slope")]
    [DataRow(TRVersion.Game.TR2X, "(2, 2) floor, (3, 3) ceiling is a different height")]
    [DataRow(TRVersion.Game.TR4, "(2, 2) floor, (3, 3) ceiling is a different height at the two ends of the diagonal. TR4 holds one step")]
    [DataRow(TRVersion.Game.TRNG, "(2, 2) floor, (3, 3) ceiling is a different height")]
    [DataRow(TRVersion.Game.TombEngine, "")]
    public void AStepOfAnotherHeightAtTheTwoEndsIsFound_ExceptInTombEngine(TRVersion.Game game, string expected)
    {
        var builder = new LevelBuilder(game);
        Room room = builder.AddRoom("Room", 6, 6).Room;
        room.Sectors[2, 2].Floor = Step(1, 2);
        room.Sectors[3, 3].Ceiling = Offset(Step(2, 1), 12);
        room.Sectors[4, 4].Floor = Step(2, 2);

        LevelFinding[] findings = [.. new DiagonalStepsCheck().Run(builder.Build())];

        Assert.AreEqual(expected.Length == 0 ? 0 : 1, findings.Length);

        if (expected.Length == 0)
            return;

        Assert.AreSame(room, findings[0].Room);
        Assert.AreEqual(LevelFindingSeverity.Warning, findings[0].Severity);
        StringAssert.Contains(findings[0].Message.ToString(), expected);
        Assert.AreEqual(new VectorInt2(2, 2), findings[0].Sector);
        CollectionAssert.AreEqual(expected.Contains("(4, 4)") ? new[] { "2,2 floor", "3,3 ceiling", "4,4 floor" } : ["2,2 floor", "3,3 ceiling"],
            findings[0].Places.Select(static place => $"{place.Sector?.X},{place.Sector?.Y} {place.Text}").ToArray());
    }

    [TestMethod]
    public void ADiagonalWallIsOneWarningOnItsSector_OnlyInTheGamesWithoutTriangles()
    {
        foreach (EngineSpec engine in EngineSpec.All)
        {
            var builder = new LevelBuilder(engine.Version);
            RoomBuilder room = builder.AddRoom("Room", 6, 6);
            room.DiagonalWall(2, 2, DiagonalSplit.XnZp).DiagonalWall(3, 4, DiagonalSplit.XpZn);
            room.Room.Sectors[4, 4].Type = SectorType.Wall;

            LevelFinding[] findings = [.. new DiagonalStepsCheck().Run(builder.Build())];

            Assert.AreEqual(engine.Version is TRVersion.Game.TR1 or TRVersion.Game.TR2 ? 1 : 0, findings.Length, engine.Name);

            if (findings.Length == 0)
                continue;

            Assert.AreEqual(LevelFindingSeverity.Warning, findings[0].Severity);
            Assert.AreEqual($"The solid half of the diagonal wall at (2, 2), (3, 4) is not solid. {engine.Name} writes one floor and one ceiling for a whole sector, so Lara can walk into the wall.", findings[0].Message.ToString());
            CollectionAssert.AreEqual(new[] { new VectorInt2(2, 2), new VectorInt2(3, 4) }, findings[0].Places.Select(static place => place.Sector).ToArray());
        }
    }

    [TestMethod]
    public void HalvesThatCrossAreFoundInEveryEngineWhoseSpecSaysSo()
    {
        foreach (EngineSpec engine in EngineSpec.All)
        {
            var builder = new LevelBuilder(engine.Version);
            builder.AddRoom("Room", 6, 6).Room.Sectors[2, 3].Floor = Step(-1, 2);

            LevelFinding[] findings = [.. new DiagonalStepsCheck().Run(builder.Build())];

            Assert.AreEqual(engine.Sectors.HasCrossingDiagonalSteps ? 0 : 1, findings.Length, engine.Name);

            if (findings.Length == 0)
                continue;

            StringAssert.Contains(findings[0].Message.ToString(), "cross", engine.Name);
            Assert.AreEqual(new VectorInt2(2, 3), findings[0].Sector, engine.Name);
        }
    }

    [TestMethod]
    [DataRow(-1, 1, true)]
    [DataRow(2, -2, true)]
    [DataRow(-1, 2, false, DisplayName = "Halves that cross beside the middle")]
    [DataRow(0, 1, false, DisplayName = "Halves that meet at an end")]
    [DataRow(1, 1, false, DisplayName = "A flat step")]
    [DataRow(0, 0, false, DisplayName = "A fold")]
    public void TombEngineCanMissAStepOfTheFloorWhoseHalvesCrossInTheMiddle(int riseAtLowXEnd, int riseAtHighXEnd, bool canMiss)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Room", 8, 8);
        SectorSurface crossing = Step(riseAtLowXEnd, riseAtHighXEnd);

        room.Room.Sectors[2, 3].Floor = crossing;

        // The engine never asks whether a ceiling is a step.
        room.Room.Sectors[3, 3].Ceiling = Offset(crossing, 12);

        LevelFinding[] findings = [.. new DiagonalStepsCheck().Run(builder.Build())];

        Assert.AreEqual(canMiss ? 1 : 0, findings.Length);

        if (!canMiss)
            return;

        StringAssert.StartsWith(findings[0].Message.ToString(), "The diagonal step of (2, 3) floor has two halves that cross exactly in the middle of the diagonal. The heights are right in Tomb Engine");
        Assert.AreEqual(new VectorInt2(2, 3), findings[0].Sector);
    }

    [TestMethod]
    public void AGhostBlockCanMakeTheHalvesCrossInTheMiddle_AndAFlatStepHalfThatASlopeCrossesCountsToo()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Room", 8, 8);

        // The drawn halves cross beside the middle, and the ghost block lifts one end of the step half.
        room.Room.Sectors[2, 2].Floor = Step(-2, 1);
        SectorSurface offsets = Step(1, 0);
        room.GhostBlock(2, 2, offsets, default);

        // The main half rises along the diagonal, and the step half is flat in the middle of it.
        var slope = new SectorSurface { DiagonalSplit = DiagonalSplit.XnZp };
        slope.SetHeight(SectorEdge.XnZn, -Click);
        slope.SetHeight(SectorEdge.XpZp, Click);
        room.Room.Sectors[4, 4].Floor = slope;

        LevelFinding[] findings = [.. new DiagonalStepsCheck().Run(builder.Build())];

        StringAssert.StartsWith(findings.Single().Message.ToString(), "The diagonal step of (2, 2) floor, (4, 4) floor has two halves that cross exactly in the middle");
    }

    [TestMethod]
    public void AWallAndAnOpeningHaveNoStep_AndTheHeightsCountAsTheCollisionHoldsThem()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder upper = builder.AddRoom("Upper", 6, 6);
        RoomBuilder lower = builder.AddRoom("Lower", 6, 6, new VectorInt3(0, -1024, 0), ceiling: 1024);
        Sector wall = upper.Room.Sectors[2, 2];

        upper.DiagonalWall(2, 2, DiagonalSplit.XnZp);
        wall.Floor.SetStepDiagonal(0, 2 * Click);

        // Both rises round to the same number of clicks, which is the step that the classic floor data gets.
        SectorSurface fine = Step(1, 1);
        fine.SetStepDiagonal(Click + 32, Click);
        upper.Room.Sectors[3, 3].Floor = fine;

        // A step of the floor over a portal: the opening has no collision.
        upper.Portal(new RectangleInt2(4, 4, 4, 4), PortalDirection.Floor, lower.Room);
        upper.Room.Sectors[4, 4].Floor.DiagonalSplit = DiagonalSplit.XnZp;
        Level level = builder.Build();

        Assert.AreEqual(0, new DiagonalStepsCheck().Run(level).Count());
        Assert.AreEqual(DiagonalStepIssue.Uneven, DiagonalStepIssues.Find(fine, EngineSpec.Of(TRVersion.Game.TR4).Sectors with { HeightGrain = 1 }), "The test needs heights that differ.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, "one slope for a whole floor or ceiling")]
    [DataRow(TRVersion.Game.TR2, "one slope for a whole floor or ceiling")]
    [DataRow(TRVersion.Game.TR4, "")]
    [DataRow(TRVersion.Game.TombEngine, "")]
    public void AWallHalfOfAGhostBlockIsFoundInAGameWithOneSlope(TRVersion.Game game, string expected)
    {
        var builder = new LevelBuilder(game);
        RoomBuilder room = builder.AddRoom("Room", 6, 6);
        room.GhostWall(2, 2, DiagonalSplit.XnZp);

        // Over a drawn wall the ghost block has no effect, and the wall has a finding of its own in such a game.
        room.DiagonalWall(4, 4, DiagonalSplit.XpZp).GhostWall(4, 4, DiagonalSplit.XnZp);

        LevelFinding[] findings = [.. new DiagonalStepsCheck().Run(builder.Build()).Where(static finding => finding.Sector != new VectorInt2(4, 4))];

        Assert.AreEqual(expected.Length == 0 ? 0 : 1, findings.Length);

        if (findings.Length > 0)
            StringAssert.Contains(findings[0].Message.ToString(), "(2, 2) floor, (2, 2) ceiling is one of a ghost block. " + EngineSpec.Of(game).Name + " writes " + expected);
    }

    [TestMethod]
    [DataRow(DiagonalSplit.XnZp, 0)]
    [DataRow(DiagonalSplit.XpZn, 0)]
    [DataRow(DiagonalSplit.XpZp, 1)]
    [DataRow(DiagonalSplit.XnZn, 1)]
    public void ADiagonalOfAGhostBlockAlongTheOtherLineThanADrawnStepIsFound(DiagonalSplit split, int expected)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Room", 6, 6);
        room.Room.Sectors[2, 3].Floor = Step(1, 1);
        room.GhostBlock(2, 3, new SectorSurface { DiagonalSplit = split }, default);

        LevelFinding[] findings = [.. new DiagonalStepsCheck().Run(builder.Build())];

        Assert.AreEqual(expected, findings.Length);

        if (expected == 0)
            return;

        StringAssert.Contains(findings[0].Message.ToString(), "runs along the other line than the drawn fold or step");
        Assert.AreEqual(new VectorInt2(2, 3), findings[0].Sector);
    }

    [TestMethod]
    public void AHiddenRoomIsLeftOut()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        Room room = builder.AddRoom("Room", 6, 6).Room;
        room.Sectors[2, 2].Floor = Step(1, 2);
        room.Properties.Hidden = true;

        Assert.AreEqual(0, new DiagonalStepsCheck().Run(builder.Build()).Count());
    }

    // A flat main half at the height 0 and a step half at the given heights at the two ends of the diagonal, in clicks.
    private static SectorSurface Step(int atLowXEnd, int atHighXEnd)
    {
        var surface = new SectorSurface { DiagonalSplit = DiagonalSplit.XnZp };
        surface.SetHeight(SectorEdge.XpZn, SurfaceHalf.Step, Click);
        surface.SetStepDiagonal(atLowXEnd * Click, atHighXEnd * Click);

        return surface;
    }

    private static SectorSurface Offset(SectorSurface surface, int clicks)
    {
        surface.Offset(clicks * Click);
        return surface;
    }
}
