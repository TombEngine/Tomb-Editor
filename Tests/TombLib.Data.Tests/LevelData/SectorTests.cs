using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// What a sector does with the step halves of its floor and ceiling: fixing the heights lets a detached step half cross the main half in the middle of the
/// diagonal but not be past it at both ends, and leaves a flat step as it always was, rotating turns the step halves with the sector, copies of a sector keep them, and the slope of a
/// detached step half is its own.
/// </summary>
[TestClass]
public class SectorTests
{
    private const int Click = 256;

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void FixingTheHeightsLeavesHalvesThatCrossInTheMiddle(bool isFloor)
    {
        Sector sector = CreateStep(isFloor, 2, -1);

        sector.FixHeights();

        Assert.AreEqual((2, -1), GetDepths(sector, isFloor));
        Assert.IsTrue((isFloor ? sector.Floor : sector.Ceiling).HalvesCross);
    }

    [TestMethod]
    [DataRow(true, -1, -3, 0, -3)]
    [DataRow(true, -3, -1, -3, 0)]
    [DataRow(true, -2, -2, 0, 0)]
    [DataRow(false, -1, -3, 0, -3)]
    [DataRow(false, -3, -1, -3, 0)]
    [DataRow(false, -2, -2, 0, 0)]
    public void AStepHalfPastTheMainHalfAtBothEndsGoesBackAtTheNearerOne(bool isFloor, int lowXEnd, int highXEnd, int expectedLowXEnd, int expectedHighXEnd)
    {
        Sector sector = CreateStep(isFloor, lowXEnd, highXEnd);

        sector.FixHeights(isFloor ? SectorVerticalPart.QA : SectorVerticalPart.WS);

        Assert.AreEqual((expectedLowXEnd, expectedHighXEnd), GetDepths(sector, isFloor));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AStepHalfThatCrossesStopsAtTheOtherSurface(bool isFloor)
    {
        // Eight clicks apart, and one end of the step half goes ten clicks past the main half.
        Sector sector = CreateStep(isFloor, -10, 1);

        sector.FixHeights();

        Assert.AreEqual((-8, 1), GetDepths(sector, isFloor));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheStepHalfOfADiagonalWallDoesNotCrossTheWall(bool isFloor)
    {
        Sector sector = CreateStep(isFloor, -2, 1);
        sector.Type = SectorType.Wall;

        sector.FixHeights();

        Assert.AreEqual((0, 1), GetDepths(sector, isFloor));
    }

    [TestMethod]
    [DataRow(SectorFace.Wall_PositiveX_QA)]
    [DataRow(SectorFace.Wall_PositiveZ_Middle)]
    [DataRow(SectorFace.Wall_NegativeZ_WS)]
    public void ATriangularWallThatShowsAWholeTextureKeepsItThroughAMirror(SectorFace face)
    {
        // The texture of a square wall stays as it is when the wall becomes a triangle.
        TextureArea texture = FaceTextures.Tile;
        var sector = new Sector(0, 8 * Click);
        sector.SetFaceTexture(face, texture);

        sector.Transform(new RectTransformation { MirrorX = true }, null, static _ => FaceShape.Triangle);

        (SectorFace mirroredFace, TextureArea mirrored) = sector.GetFaceTextures().Single();
        Assert.AreEqual((texture.TexCoord1, texture.TexCoord0, texture.TexCoord2), (mirrored.TexCoord0, mirrored.TexCoord1, mirrored.TexCoord2));

        // Undo and the loading of a level set the textures again.
        var restored = new Sector(0, 8 * Click);
        restored.SetFaceTexture(mirroredFace, mirrored);

        Assert.AreEqual(mirrored, restored.GetFaceTexture(mirroredFace));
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
    public void FixingTheHeightsWithASnapRoundsTheStepHalf()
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

    // A sector eight clicks high with a diagonal step, whose step half is so many clicks on its own side of the main half at the two ends of the diagonal.
    private static Sector CreateStep(bool isFloor, int depthAtLowXEnd, int depthAtHighXEnd)
    {
        var sector = new Sector(0, 8 * Click);
        ref SectorSurface surface = ref isFloor ? ref sector.Floor : ref sector.Ceiling;
        int main = isFloor ? 0 : 8 * Click, away = isFloor ? -Click : Click;

        surface.DiagonalSplit = DiagonalSplit.XpZn;
        surface.SetStepDiagonal(main + (depthAtLowXEnd * away), main + (depthAtHighXEnd * away));
        return sector;
    }

    private static (int AtLowXEnd, int AtHighXEnd) GetDepths(Sector sector, bool isFloor)
    {
        (int atLowXEnd, int atHighXEnd) = (isFloor ? sector.Floor : sector.Ceiling).GetStepDepth(isFloor);
        return (atLowXEnd / Click, atHighXEnd / Click);
    }
}
