using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// What a sector does with the step halves of its floor and ceiling: fixing the heights keeps a detached step half from crossing the main half along the
/// diagonal and leaves a flat step as it always was, rotating turns the step halves with the sector, copies of a sector keep them, and the slope of a
/// detached step half is its own.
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
    public void AFloorSplitFollowsTheFloorThatTheCeilingPushesDown()
    {
        var sector = new Sector(6 * Click, 4 * Click);
        sector.ExtraFloorSplits.Add(new SectorSplit(6 * Click));

        sector.FixHeights();

        Assert.AreEqual(4 * Click, sector.Floor.Max, "The floor gives way to the ceiling.");
        Assert.AreEqual(4 * Click, sector.ExtraFloorSplits[0].Max, "The split is not above the floor.");
    }

    [TestMethod]
    [DataRow(null, 0)]
    [DataRow(SectorVerticalPart.QA, 0)]
    [DataRow(SectorVerticalPart.WS, 0)]
    [DataRow(null, Click)]
    public void FixingTheHeightsOnceIsEnough(SectorVerticalPart? surface, int snapHeight)
    {
        var random = new Random(3);

        for (int count = 0; count < 20_000; count++)
        {
            Sector sector = CreateDisordered(random, snapHeight);
            string before = SectorText.Describe(sector);

            sector.FixHeights(surface, snapHeight);
            string once = SectorText.Describe(sector);
            sector.FixHeights(surface, snapHeight);

            Assert.AreEqual(once, SectorText.Describe(sector), $"Before: {before}");

            if (surface is null)
                AssertInOrder(sector, before);
        }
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

    [TestMethod]
    public void ADetachedStepHalfThatTiltsSlidesOnItsOwnFaceAndTheFlatMainHalfDoesNot()
    {
        // The step half of the split XpZn (the face Floor) falls four clicks toward negative X; the main half (the face Floor_Triangle2) is flat.
        var sector = new Sector(0, 16 * Click);
        sector.Floor.DiagonalSplit = DiagonalSplit.XpZn;
        sector.Floor.XnZp = -4 * Click;
        sector.Floor.SetStepDiagonal(-4 * Click, 0);

        Direction slide = Direction.NegativeX;

        // Each quarter turn takes the sector, its halves and the way down along with it.
        for (int turn = 0; turn < 4; turn++)
        {
            SectorFace stepFace = sector.Floor.HalfOf(SectorFace.Floor) == SurfaceHalf.Step ? SectorFace.Floor : SectorFace.Floor_Triangle2;
            int stepIndex = stepFace == SectorFace.Floor ? 0 : 1;

            foreach (Sector.SlopeCalculationMode mode in new[] { Sector.SlopeCalculationMode.Legacy, Sector.SlopeCalculationMode.TombEngine })
            {
                Direction[] slides = sector.GetFloorTriangleSlopeDirections(mode);

                Assert.AreEqual(slide, slides[stepIndex], $"{sector.Floor.DiagonalSplit}, {mode}: the step half slides down its own tilt.");
                Assert.AreEqual(Direction.None, slides[1 - stepIndex], $"{sector.Floor.DiagonalSplit}, {mode}: the main half is flat.");
            }

            int[] lowest = [sector.GetTriangleMinimumFloorPoint(0), sector.GetTriangleMinimumFloorPoint(1)];
            CollectionAssert.AreEquivalent(new[] { -4 * Click, 0 }, lowest, $"{sector.Floor.DiagonalSplit}: the lowest point of each half.");

            sector.Transform(new RectTransformation { QuadrantRotation = 1 }, onlyFloor: true);
            slide = TurnedOnce(slide);
        }
    }

    [TestMethod]
    public void ADetachedStepHalfThatIsFlatDoesNotSlide()
    {
        var sector = new Sector(0, 16 * Click);
        sector.Floor.DiagonalSplit = DiagonalSplit.XnZn;
        sector.Floor.SetStepDiagonal(-3 * Click, -3 * Click);
        sector.Floor.XpZp = -3 * Click;

        CollectionAssert.AreEqual(new[] { Direction.None, Direction.None }, sector.GetFloorTriangleSlopeDirections(Sector.SlopeCalculationMode.Legacy));

        Vector3[] normals = sector.GetFloorTriangleNormals();
        Assert.IsTrue(normals.All(normal => normal == Vector3.UnitY), "Both halves face straight up.");
    }

    /// <summary>A direction after a counterclockwise quarter turn of the sector, seen with Z up: positive X goes to positive Z.</summary>
    private static Direction TurnedOnce(Direction direction) => direction switch
    {
        Direction.PositiveX => Direction.PositiveZ,
        Direction.PositiveZ => Direction.NegativeX,
        Direction.NegativeX => Direction.NegativeZ,
        _ => Direction.PositiveX
    };

    // A sector whose heights, splits and halves are in no order at all; the heights are whole clicks only when they are not rounded.
    private static Sector CreateDisordered(Random random, int snapHeight)
    {
        var sector = new Sector(0, 0) { Floor = Surface(), Ceiling = Surface() };

        for (int count = random.Next(3); count > 0; count--)
            sector.ExtraFloorSplits.Add(Split());

        for (int count = random.Next(3); count > 0; count--)
            sector.ExtraCeilingSplits.Add(Split());

        return sector;

        int Height()
            => snapHeight > 0 ? random.Next(8 * Click) : random.Next(8) * Click;

        SectorSplit Split()
            => new() { XnZp = Height(), XpZp = Height(), XpZn = Height(), XnZn = Height() };

        SectorSurface Surface()
        {
            var surface = new SectorSurface { XnZp = Height(), XpZp = Height(), XpZn = Height(), XnZn = Height(), DiagonalSplit = (DiagonalSplit)random.Next(5) };

            if (surface.DiagonalSplit != DiagonalSplit.None && random.Next(2) == 0)
                surface.SetStepDiagonal(Height(), Height());

            return surface;
        }
    }

    private static void AssertInOrder(Sector sector, string before)
    {
        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
        {
            int[] heights =
            [
                .. sector.ExtraFloorSplits.Select(split => split.GetEdge(corner)).Reverse(),
                sector.Floor.GetHeight(corner),
                sector.Ceiling.GetHeight(corner),
                .. sector.ExtraCeilingSplits.Select(split => split.GetEdge(corner))
            ];

            CollectionAssert.AreEqual(heights.Order().ToArray(), heights, $"The corner {corner}.\nBefore: {before}\nAfter: {SectorText.Describe(sector)}");
        }
    }
}
