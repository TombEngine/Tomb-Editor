using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// What a sector does with the step halves of its floor and ceiling: fixing the heights keeps a detached step half from crossing the main half along the
/// diagonal and leaves a flat step as it always was, rotating turns the step halves with the sector, and copies of a sector keep them.
/// </summary>
[TestClass]
public class SectorTests
{
    private const int Click = 256;

    [TestMethod]
    public void FixingTheHeightsKeepsADetachedFloorStepHalfAtOrBelowTheMainHalf()
    {
        var sector = new Sector(0, 16 * Click);
        sector.Floor.DiagonalSplit = DiagonalSplit.XpZn;
        sector.Floor.SetStepDiagonal(2 * Click, -Click);

        sector.FixHeights();

        Assert.AreEqual((0, -Click), sector.Floor.GetStepDiagonal(), "The crossing end comes down to the main half; the other end stays.");
        Assert.AreEqual(0, sector.Floor.Max, "No point of the floor is above the main half.");
    }

    [TestMethod]
    public void FixingTheHeightsKeepsADetachedCeilingStepHalfAtOrAboveTheMainHalf()
    {
        var sector = new Sector(0, 8 * Click);
        sector.Ceiling.DiagonalSplit = DiagonalSplit.XnZn;
        sector.Ceiling.SetStepDiagonal(7 * Click, 10 * Click);

        sector.FixHeights(SectorVerticalPart.WS);

        Assert.AreEqual((8 * Click, 10 * Click), sector.Ceiling.GetStepDiagonal());
    }

    [TestMethod]
    public void FixingTheHeightsOnlyOnTheFloorLeavesTheCeilingStepHalf()
    {
        var sector = new Sector(0, 8 * Click);
        sector.Ceiling.DiagonalSplit = DiagonalSplit.XnZn;
        sector.Ceiling.SetStepDiagonal(7 * Click, 10 * Click);

        sector.FixHeights(SectorVerticalPart.QA);

        Assert.AreEqual((7 * Click, 10 * Click), sector.Ceiling.GetStepDiagonal());
    }

    [TestMethod]
    public void FixingTheHeightsWithASnapRoundsTheStepHalfWithoutCrossingTheMainHalf()
    {
        var sector = new Sector(0, 16 * Click);
        sector.Floor.DiagonalSplit = DiagonalSplit.XnZp;
        sector.Floor.SetStepDiagonal(-300, 100);

        sector.FixHeights(snapHeight: Click);

        Assert.AreEqual((-Click, 0), sector.Floor.GetStepDiagonal());
    }

    [TestMethod]
    public void FixingTheHeightsLeavesAFlatStepAsItWas()
    {
        // A flat step above the main half: the shape of old levels, which fixing the heights has never changed.
        var sector = new Sector(0, 16 * Click);
        sector.Floor.DiagonalSplit = DiagonalSplit.XpZn;
        sector.Floor.XnZp = 4 * Click;
        SectorSurface before = sector.Floor;

        sector.FixHeights();

        Assert.AreEqual(before, sector.Floor);
        Assert.IsFalse(sector.Floor.StepHalfDetached);
    }

    [TestMethod]
    public void RotatingASectorTurnsTheStepHalvesOfTheSurfacesItRotates()
    {
        var sector = new Sector(0, 16 * Click);
        sector.Floor.DiagonalSplit = DiagonalSplit.XpZn;
        sector.Floor.SetStepDiagonal(-Click, -2 * Click);
        sector.Ceiling.DiagonalSplit = DiagonalSplit.XpZn;
        sector.Ceiling.SetStepDiagonal(17 * Click, 18 * Click);

        // A half turn swaps the two ends of the diagonal.
        sector.Transform(new RectTransformation { QuadrantRotation = 2 }, onlyFloor: true);

        Assert.AreEqual(DiagonalSplit.XnZp, sector.Floor.DiagonalSplit);
        Assert.AreEqual((-2 * Click, -Click), sector.Floor.GetStepDiagonal());
        Assert.AreEqual(DiagonalSplit.XpZn, sector.Ceiling.DiagonalSplit, "The ceiling is not rotated.");
        Assert.AreEqual((17 * Click, 18 * Click), sector.Ceiling.GetStepDiagonal());
    }

    [TestMethod]
    public void ACopyOfASectorKeepsTheStepHalves()
    {
        var sector = new Sector(0, 16 * Click);
        sector.Floor.DiagonalSplit = DiagonalSplit.XnZn;
        sector.Floor.SetStepDiagonal(-Click, -2 * Click);
        sector.Ceiling.DiagonalSplit = DiagonalSplit.XpZp;
        sector.Ceiling.SetStepDiagonal(17 * Click, 18 * Click);

        Sector clone = sector.Clone();
        var replaced = new Sector(0, 16 * Click);
        replaced.ReplaceGeometry(new Level(), sector);

        foreach (Sector copy in new[] { clone, replaced })
        {
            Assert.AreEqual((-Click, -2 * Click), copy.Floor.GetStepDiagonal());
            Assert.AreEqual((17 * Click, 18 * Click), copy.Ceiling.GetStepDiagonal());
        }
    }
}
