using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombLib.Tests.LevelData;

/// <summary>
/// The sectors of a region: a rectangle stays a rectangle, a shape keeps exactly its sectors in one form (tight bounds, a full shape stored as a rectangle), and splitting into rectangles and
/// building from them give the same sectors back. A sector held as one diagonal half joins and splits by the rules of the parts, and counts as its whole sector everywhere else.
/// </summary>
[TestClass]
public sealed class SectorRegionTests
{
    // A checkerboard of 4 by 3: the sectors whose X and Z add up to an even number, from (0, 0).
    private static SectorRegion Checkerboard()
    {
        SectorRegion region = new RectangleInt2(0, 0, 3, 2);

        for (int z = 0; z <= 2; z++)
        {
            for (int x = 0; x <= 3; x++)
            {
                if ((x + z) % 2 != 0)
                    region = region.Without(new VectorInt2(x, z));
            }
        }

        return region;
    }

    private static List<VectorInt2> SectorsOf(RectangleInt2 rectangle)
    {
        var sectors = new List<VectorInt2>();

        for (int z = rectangle.Y0; z <= rectangle.Y1; z++)
        {
            for (int x = rectangle.X0; x <= rectangle.X1; x++)
                sectors.Add(new VectorInt2(x, z));
        }

        return sectors;
    }

    [TestMethod]
    public void ARectangleIsAWholeRectangle_AndGivesItselfBack()
    {
        SectorRegion region = new RectangleInt2(2, 3, 5, 4);

        Assert.IsTrue(region.IsWholeRectangle);
        Assert.IsTrue(region.TryGetRectangle(out RectangleInt2 rectangle));
        Assert.AreEqual(new RectangleInt2(2, 3, 5, 4), rectangle);
        Assert.AreEqual(8, region.Count);
        CollectionAssert.AreEqual(SectorsOf(new RectangleInt2(2, 3, 5, 4)), region.SectorsWidened().ToList());
        CollectionAssert.AreEqual(new[] { new RectangleInt2(2, 3, 5, 4) }, region.ToRectangles().ToArray());
    }

    [TestMethod]
    public void ACheckerboardHoldsExactlyItsSectors_RowByRow()
    {
        SectorRegion region = Checkerboard();
        List<VectorInt2> expected = [.. SectorsOf(new RectangleInt2(0, 0, 3, 2)).Where(static sector => (sector.X + sector.Y) % 2 == 0)];

        Assert.IsFalse(region.IsWholeRectangle);
        Assert.IsFalse(region.TryGetRectangle(out RectangleInt2 bounds));
        Assert.AreEqual(new RectangleInt2(0, 0, 3, 2), bounds);
        Assert.AreEqual(6, region.Count);
        CollectionAssert.AreEqual(expected, region.SectorsWidened().ToList());

        foreach (VectorInt2 sector in SectorsOf(new RectangleInt2(-1, -1, 4, 3)))
            Assert.AreEqual(expected.Contains(sector), region.Contains(sector), sector.ToString());
    }

    [TestMethod]
    public void TheBoundsShrinkWhenTheOuterSectorsAreRemoved()
    {
        SectorRegion region = new SectorRegion(new RectangleInt2(0, 0, 4, 4)).Except(new RectangleInt2(0, 0, 4, 0)).Without(new VectorInt2(4, 4));

        Assert.AreEqual(new RectangleInt2(0, 1, 4, 4), region.Bounds);
        Assert.AreEqual(19, region.Count);

        SectorRegion column = region.Except(new RectangleInt2(0, 1, 3, 4));

        Assert.IsTrue(column.IsWholeRectangle, "The last column is a rectangle again.");
        Assert.AreEqual(new RectangleInt2(4, 1, 4, 3), column.Bounds);
    }

    [TestMethod]
    public void FillingTheHolesGivesTheRectangle_EqualToTheRectangleItself()
    {
        SectorRegion filled = Checkerboard().Union(new RectangleInt2(0, 0, 3, 2));
        SectorRegion stepByStep = Checkerboard();

        foreach (VectorInt2 sector in SectorsOf(new RectangleInt2(0, 0, 3, 2)))
            stepByStep = stepByStep.With(sector);

        Assert.IsTrue(filled.IsWholeRectangle);
        Assert.AreEqual<SectorRegion>(new RectangleInt2(0, 0, 3, 2), filled);
        Assert.AreEqual<SectorRegion>(new RectangleInt2(0, 0, 3, 2), stepByStep);
        Assert.AreEqual(filled.GetHashCode(), stepByStep.GetHashCode());
    }

    [TestMethod]
    public void RegionsWithTheSameSectorsAreEqual_HowEverTheyWereMade()
    {
        SectorRegion lShape = new SectorRegion(new RectangleInt2(0, 0, 2, 2)).Except(new RectangleInt2(1, 1, 2, 2));
        SectorRegion sameLShape = SectorRegion.FromRectangles([new RectangleInt2(0, 0, 0, 2), new RectangleInt2(0, 0, 2, 0)]);
        SectorRegion otherShape = lShape.Without(new VectorInt2(0, 2)).With(new VectorInt2(2, 2));

        Assert.AreEqual(lShape, sameLShape);
        Assert.IsTrue(lShape == sameLShape);
        Assert.AreEqual(lShape.GetHashCode(), sameLShape.GetHashCode());
        Assert.AreNotEqual(lShape, otherShape);
        Assert.AreNotEqual<SectorRegion>(lShape, lShape.Bounds, "A shape is not its bounds.");
    }

    [TestMethod]
    public void TheRectanglesOfARegionDoNotOverlap_AndBuildTheSameRegionAgain()
    {
        SectorRegion[] regions =
        [
            Checkerboard(),
            new SectorRegion(new RectangleInt2(0, 0, 5, 5)).Except(new RectangleInt2(2, 2, 3, 3)),
            SectorRegion.FromRectangles([new RectangleInt2(0, 0, 1, 3), new RectangleInt2(4, 1, 6, 2), new RectangleInt2(1, 3, 5, 3)])
        ];

        foreach (SectorRegion region in regions)
        {
            IReadOnlyList<RectangleInt2> rectangles = region.ToRectangles();
            List<VectorInt2> covered = [.. rectangles.SelectMany(SectorsOf)];

            Assert.AreEqual(region.Count, covered.Count, region + ": the rectangles overlap or miss a sector.");
            Assert.AreEqual(region.Count, covered.Distinct().Count(), region + ": the rectangles overlap.");
            Assert.IsTrue(covered.All(region.Contains), region + ": a rectangle holds a sector outside the region.");
            Assert.AreEqual(region, SectorRegion.FromRectangles(rectangles), region + ": the rectangles do not build the region again.");
        }
    }

    [TestMethod]
    public void AShapeMovedToNegativeCoordinatesSplitsIntoRectanglesAndBuildsTheSameRegionAgain()
    {
        // Moved left and down so that every sector has a negative X and runs start below zero.
        SectorRegion moved = new SectorRegion(new RectangleInt2(0, 0, 3, 3)).Except(new RectangleInt2(1, 1, 2, 2)).Translate(new VectorInt2(-6, -5));
        IReadOnlyList<RectangleInt2> rectangles = moved.ToRectangles();

        CollectionAssert.AreEqual(
            new[] { new RectangleInt2(-6, -5, -3, -5), new RectangleInt2(-6, -4, -6, -3), new RectangleInt2(-3, -4, -3, -3), new RectangleInt2(-6, -2, -3, -2) },
            rectangles.ToArray());
        Assert.AreEqual(moved, SectorRegion.FromRectangles(rectangles));
        CollectionAssert.AreEqual(moved.SectorsWidened().ToList(), rectangles.SelectMany(SectorsOf).OrderBy(static sector => sector.Y).ThenBy(static sector => sector.X).ToList());
    }

    [TestMethod]
    public void RowsWithTheSameRunsMergeIntoOneRectangle()
    {
        // A ring of 4 by 4 with a hole of 2 by 2: a full top row, two rows of two runs, a full bottom row.
        SectorRegion ring = new SectorRegion(new RectangleInt2(0, 0, 3, 3)).Except(new RectangleInt2(1, 1, 2, 2));

        CollectionAssert.AreEqual(
            new[] { new RectangleInt2(0, 0, 3, 0), new RectangleInt2(0, 1, 0, 2), new RectangleInt2(3, 1, 3, 2), new RectangleInt2(0, 3, 3, 3) },
            ring.ToRectangles().ToArray());
    }

    [TestMethod]
    public void IntersectAndTranslateKeepTheShape_AsACropOfTheRoomMovesTheSelection()
    {
        // A crop to (1, 0)-(3, 2) keeps the checkerboard sectors inside it, and the room's corner moves to (1, 0).
        SectorRegion cropped = Checkerboard().Intersect(new RectangleInt2(1, 0, 3, 2)).Translate(new VectorInt2(-1, 0));
        List<VectorInt2> expected = [.. SectorsOf(new RectangleInt2(1, 0, 3, 2)).Where(static sector => (sector.X + sector.Y) % 2 == 0).Select(static sector => sector - new VectorInt2(1, 0))];

        CollectionAssert.AreEqual(expected, cropped.SectorsWidened().ToList());
        Assert.AreEqual(new RectangleInt2(0, 0, 2, 2), cropped.Bounds);
        Assert.IsTrue(Checkerboard().Intersect(new RectangleInt2(10, 10, 12, 12)).IsEmpty);
    }

    [TestMethod]
    public void RemovingEverySectorGivesTheEmptyRegion()
    {
        SectorRegion region = new SectorRegion(new RectangleInt2(2, 2, 3, 2)).Without(new VectorInt2(2, 2)).Without(new VectorInt2(3, 2));

        Assert.IsTrue(region.IsEmpty);
        Assert.AreEqual(SectorRegion.Empty, region);
        Assert.AreEqual(0, region.Count);
        Assert.IsFalse(region.Contains(2, 2));
        Assert.AreEqual(0, region.ToRectangles().Count);
        Assert.AreEqual(SectorRegion.Empty, SectorRegion.FromRectangles([]));
        Assert.AreEqual<SectorRegion>(SectorRegion.Empty, new RectangleInt2(3, 3, 2, 2), "A rectangle whose corners are swapped holds nothing.");
    }

    private static readonly SectorPart s_floorNw = SectorPart.Half(SectorEdge.XnZp, SectorVerticalPart.QA);
    private static readonly SectorPart s_floorSe = SectorPart.Half(SectorEdge.XpZn, SectorVerticalPart.QA);
    private static readonly SectorPart s_ceilingNw = SectorPart.Half(SectorEdge.XnZp, SectorVerticalPart.WS);

    [TestMethod]
    public void HalvesJoinAndSplitByTheRulesOfTheParts()
    {
        var position = new VectorInt2(2, 1);
        SectorRegion region = new SectorRegion(new RectangleInt2(1, 1, 2, 1)).WithPart(position, s_floorNw);

        Assert.AreEqual(s_floorNw, region.PartAt(position));
        Assert.AreEqual(SectorPart.Whole, region.PartAt(1, 1));
        Assert.AreEqual(SectorPart.None, region.PartAt(3, 1));
        Assert.IsTrue(region.HasHalves);
        Assert.IsTrue(region.IsWholeRectangle, "A half counts as its sector for the shape.");
        Assert.AreEqual(2, region.Count);

        // The two halves of one surface make the whole sector, and so does adding the whole sector over a half.
        Assert.AreEqual(new SectorRegion(new RectangleInt2(1, 1, 2, 1)), region.With(position, s_floorSe));
        Assert.AreEqual(new SectorRegion(new RectangleInt2(1, 1, 2, 1)), region.With(position));
        Assert.AreEqual(new SectorRegion(new RectangleInt2(1, 1, 2, 1)), region.With(position, SectorPart.Whole));

        // A half adds nothing to a whole sector or to itself; a half of the other surface replaces the half.
        Assert.AreEqual(region, region.With(position, s_floorNw));
        Assert.AreEqual(SectorPart.Whole, region.With(new VectorInt2(1, 1), s_floorNw).PartAt(1, 1));
        Assert.AreEqual(s_ceilingNw, region.With(position, s_ceilingNw).PartAt(position));

        // Taking a half out of a whole sector leaves the other half; taking out the held half takes out the sector; another part changes nothing.
        Assert.AreEqual(s_floorSe, new SectorRegion(new RectangleInt2(position, position)).Without(position, s_floorNw).PartAt(position));
        Assert.AreEqual(new SectorRegion(new RectangleInt2(1, 1, 1, 1)), region.Without(position, s_floorNw));
        Assert.AreEqual(region, region.Without(position, s_floorSe));
        Assert.AreEqual(region, region.Without(position, s_ceilingNw));
        Assert.AreEqual(new SectorRegion(new RectangleInt2(1, 1, 1, 1)), region.Without(position, SectorPart.Whole));
        Assert.AreEqual(new SectorRegion(new RectangleInt2(1, 1, 1, 1)), region.WithPart(position, SectorPart.None));

        // Widening keeps the sectors and drops the halves.
        Assert.AreEqual(new SectorRegion(new RectangleInt2(1, 1, 2, 1)), region.Widened());
    }

    [TestMethod]
    public void HalvesCountInTheEqualityAndFollowTheRectangleOperations()
    {
        var position = new VectorInt2(1, 1);
        SectorRegion region = Checkerboard().WithPart(position, s_floorNw);

        Assert.AreNotEqual(Checkerboard(), region);
        Assert.AreNotEqual(Checkerboard().WithPart(position, s_floorSe), region);
        Assert.AreEqual(Checkerboard().WithPart(position, s_floorNw), region);
        Assert.AreEqual(Checkerboard().WithPart(position, s_floorNw).GetHashCode(), region.GetHashCode());
        CollectionAssert.AreEqual(Checkerboard().SectorsWidened().ToList(), region.SectorsWidened().ToList());
        CollectionAssert.AreEqual(Checkerboard().ToRectangles().ToList(), region.ToRectangles().ToList());

        // Only the cell of the half is listed as a half, in the order of the sectors.
        List<SectorCell> cells = [.. region.Cells];
        Assert.AreEqual(Checkerboard().Count, cells.Count);
        Assert.AreEqual(new SectorCell(position, s_floorNw), cells.Single(cell => cell.Part.IsHalf));

        // A rectangle added over the half makes it whole; one taken out takes it out; a crop keeps it, and a move moves it.
        Assert.AreEqual(SectorPart.Whole, region.Union(new RectangleInt2(0, 1, 1, 1)).PartAt(position));
        Assert.IsFalse(region.Except(new RectangleInt2(1, 1, 1, 1)).HasHalves);
        Assert.AreEqual(s_floorNw, region.Union(new RectangleInt2(0, 0, 0, 0)).PartAt(position));
        Assert.AreEqual(s_floorNw, region.Except(new RectangleInt2(0, 0, 0, 0)).PartAt(position));
        Assert.AreEqual(s_floorNw, region.Intersect(new RectangleInt2(1, 0, 3, 2)).Translate(new VectorInt2(-1, 0)).PartAt(position - new VectorInt2(1, 0)));
        Assert.IsFalse(region.Intersect(new RectangleInt2(2, 0, 3, 2)).HasHalves);
    }

    [TestMethod]
    public void AHalfThatTheSplitNoLongerHasReadsAsTheWholeSector()
    {
        var level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        Sector sector = room.Sectors[2, 2];
        sector.Floor.DiagonalSplit = DiagonalSplit.XpZn;
        SectorRegion region = new SectorRegion(new RectangleInt2(2, 2, 3, 2))
            .WithPart(new VectorInt2(2, 2), s_floorNw)
            .WithPart(new VectorInt2(3, 2), s_floorNw);

        // (2, 2) has the split; (3, 2) has none.
        SectorRegion resolved = region.Resolve(room);
        Assert.AreEqual(s_floorNw, resolved.PartAt(2, 2));
        Assert.AreEqual(SectorPart.Whole, resolved.PartAt(3, 2));

        // A ceiling half needs a split of the ceiling; a split turned by a quarter cuts through the corner of the half.
        Assert.AreEqual(SectorPart.Whole, region.WithPart(new VectorInt2(2, 2), s_ceilingNw).Resolve(room).PartAt(2, 2));
        sector.Floor.DiagonalSplit = DiagonalSplit.XpZp;
        Assert.AreEqual(SectorPart.Whole, region.Resolve(room).PartAt(2, 2));
        Assert.IsFalse(region.Resolve(room).HasHalves);

        sector.Floor.DiagonalSplit = DiagonalSplit.XnZp;
        Assert.AreEqual(s_floorNw, region.Resolve(room).PartAt(2, 2), "The split XnZp has the half at the corner XnZp.");
    }
}
