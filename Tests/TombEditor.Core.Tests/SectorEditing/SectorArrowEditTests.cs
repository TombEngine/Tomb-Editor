using System.Numerics;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Utils;

namespace TombEditor.Tests.SectorEditing;

/// <summary>
/// The corners that an edit by a selection arrow moves. The 3D view draws the arrows on split sectors from <see cref="SectorArrowEdit.MovedCorners"/>, so the edit itself must move
/// exactly those corners of the half that the key moves, or the drawing would show something other than what the keys do.
/// </summary>
[TestClass]
public sealed class SectorArrowEditTests
{
    private const int X = 1;
    private const int Z = 1;

    [TestMethod]
    public void TheEditMovesTheCornersOfTheKeysHalfThatTheArrowsAreDrawnFrom_AndNothingOfTheOtherHalf()
    {
        foreach (ArrowType arrow in Enum.GetValues<ArrowType>().Where(arrow => arrow != ArrowType.EntireFace))
        {
            foreach (DiagonalSplit split in Enum.GetValues<DiagonalSplit>())
            {
                foreach (SurfaceHalf half in new[] { SurfaceHalf.Main, SurfaceHalf.Step })
                {
                    foreach (SectorVerticalPart vertical in new[] { SectorVerticalPart.QA, SectorVerticalPart.WS })
                    {
                        foreach (int increment in new[] { 256, -256 })
                        {
                            string label = $"{arrow} on split {split}, the {half} half of {vertical} by {increment}";
                            Room room = CreateRoom(split);
                            Sector sector = room.Sectors[X, Z];
                            SurfaceHalf otherHalf = half == SurfaceHalf.Main ? SurfaceHalf.Step : SurfaceHalf.Main;
                            int[] before = Heights(sector, vertical, half);
                            int[] otherBefore = Heights(sector, vertical, otherHalf);

                            bool applied = SectorArrowEdit.Apply(room, X, Z, arrow, vertical, increment, half, autoSwitchDiagonals: false);

                            SectorCorners expected = SectorArrowEdit.MovedCorners(arrow, split, half);
                            int[] after = Heights(sector, vertical, half);
                            SectorCorners moved = SectorCorners.None;

                            for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
                            {
                                int change = after[(int)corner] - before[(int)corner];

                                if (change == 0)
                                    continue;

                                Assert.AreEqual(increment, change, $"{label}: the corner {corner}.");
                                moved |= corner.ToCorners();
                            }

                            Assert.AreEqual(expected, moved, label);
                            Assert.AreEqual(applied, moved != SectorCorners.None, label);

                            if (split != DiagonalSplit.None)
                            {
                                int[] otherAfter = Heights(sector, vertical, otherHalf);

                                foreach (SectorEdge corner in OwnCornersOf(split, otherHalf))
                                    Assert.AreEqual(otherBefore[(int)corner], otherAfter[(int)corner], $"{label}: the other half at {corner}.");
                            }
                        }
                    }
                }
            }
        }
    }

    [TestMethod]
    public void TheStepsOfAnAreaMoveAsInTheOldEditor()
    {
        (int[] Heights, string Name)[] shapes = [([0, 0, 0, 0], "flat"), ([512, 512, 0, 512], "one corner low"), ([0, 512, 512, 512], "one corner low"), ([128, 256, 384, 512], "bent")];

        foreach (ArrowType arrow in Enum.GetValues<ArrowType>().Where(arrow => arrow is not (ArrowType.EntireFace or ArrowType.DiagonalNWSE or ArrowType.DiagonalNESW)))
        {
            foreach (DiagonalSplit split in Enum.GetValues<DiagonalSplit>().Where(split => split != DiagonalSplit.None))
            {
                foreach (SectorVerticalPart vertical in new[] { SectorVerticalPart.QA, SectorVerticalPart.WS })
                {
                    foreach ((int[] heights, string name) in shapes)
                    {
                        foreach (int increment in new[] { 256, -256 })
                        {
                            foreach (bool drag in new[] { false, true })
                            {
                                Room expected = CreateRoom(split);
                                Room actual = CreateRoom(split);
                                SetHeights(expected.Sectors[X, Z], vertical, heights);
                                SetHeights(actual.Sectors[X, Z], vertical, heights);

                                RaiseStepAsTheOldEditor(expected, arrow, vertical, increment, drag);
                                SectorRegionRaise.Apply(actual, new RectangleInt2(X, Z, X + 1, Z), arrow, vertical, increment, smooth: false, oppositeDiagonalCorner: false,
                                    autoSwitchDiagonals: drag, autoUpdateThroughPortal: true, grabbedFace: drag, raiseConnectedHalves: true, (_, _) => { });

                                string label = $"{arrow} on a {name} step {split}, {vertical} by {increment}{(drag ? " with the drag tool" : "")}";
                                CollectionAssert.AreEqual(Heights(expected.Sectors[X, Z], vertical, SurfaceHalf.Main), Heights(actual.Sectors[X, Z], vertical, SurfaceHalf.Main), label);
                                Assert.AreEqual(SplitOf(expected.Sectors[X, Z], vertical), SplitOf(actual.Sectors[X, Z], vertical), label);
                                Assert.AreNotEqual(0, Heights(actual.Sectors[X + 1, Z], vertical, SurfaceHalf.Main).Zip(Heights(CreateRoom(split).Sectors[X + 1, Z], vertical, SurfaceHalf.Main),
                                    static (first, second) => Math.Abs(first - second)).Sum(), $"{label}: the plain sector beside it moves.");
                            }
                        }
                    }
                }
            }
        }
    }

    [TestMethod]
    public void AStepAloneAHalfOfAnAreaAndTheKeysOfTheOtherHalfStillShapeTheStep()
    {
        void Raise(Room room, SectorRegion region, bool otherHalf)
            => SectorRegionRaise.Apply(room, region, ArrowType.EdgeN, SectorVerticalPart.QA, 256, smooth: false, otherHalf, autoSwitchDiagonals: false, autoUpdateThroughPortal: true, grabbedFace: false,
                raiseConnectedHalves: true, (_, _) => { });

        SectorRegion area = new RectangleInt2(X, Z, X + 1, Z);
        int before = CreateRoom(DiagonalSplit.XnZp).Sectors[X, Z].Floor.XnZp;

        Room kept = CreateRoom(DiagonalSplit.XnZp);
        Raise(kept, area, otherHalf: false);
        Assert.AreEqual(before, kept.Sectors[X, Z].Floor.XnZp);

        Room alone = CreateRoom(DiagonalSplit.XnZp);
        Raise(alone, new RectangleInt2(X, Z, X, Z), otherHalf: false);
        Assert.AreEqual(before + 256, alone.Sectors[X, Z].Floor.XnZp);

        Room half = CreateRoom(DiagonalSplit.XnZp);
        Raise(half, area.WithPart(new VectorInt2(X, Z), SectorPart.Half(SectorEdge.XnZp, SectorVerticalPart.QA)), otherHalf: false);
        Assert.AreEqual(before + 256, half.Sectors[X, Z].Floor.XnZp);

        Room step = CreateRoom(DiagonalSplit.XnZp);
        Raise(step, area, otherHalf: true);
        Assert.IsTrue(step.Sectors[X, Z].Floor.StepHalfDetached);
    }

    // What the editor did to a diagonal step before the halves had heights of their own.
    private static void RaiseStepAsTheOldEditor(Room room, ArrowType arrow, SectorVerticalPart vertical, int increment, bool autoSwitchDiagonals)
    {
        if (arrow <= ArrowType.EdgeW)
            return;

        Sector sector = room.Sectors[X, Z];
        bool isFloor = vertical == SectorVerticalPart.QA;

        (SectorEdge corner, SectorEdge next, DiagonalSplit opposite, DiagonalSplit same) = arrow switch
        {
            ArrowType.CornerNW => (SectorEdge.XnZp, SectorEdge.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZp),
            ArrowType.CornerNE => (SectorEdge.XpZp, SectorEdge.XpZn, DiagonalSplit.XnZn, DiagonalSplit.XpZp),
            ArrowType.CornerSE => (SectorEdge.XpZn, SectorEdge.XnZn, DiagonalSplit.XnZp, DiagonalSplit.XpZn),
            _ => (SectorEdge.XnZn, SectorEdge.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XnZn)
        };

        DiagonalSplit split = SplitOf(sector, vertical);
        bool isLevel = sector.GetHeight(vertical, corner) == sector.GetHeight(vertical, next);
        bool isInvalid = isFloor ? increment < 0 : increment > 0;

        if (split == same)
        {
            if (isLevel && isInvalid)
                return;
        }
        else if (autoSwitchDiagonals && split == opposite && isLevel && !isInvalid)
        {
            sector.Transform(new RectTransformation { QuadrantRotation = 2 }, isFloor);
        }
        else
        {
            return;
        }

        SectorHeights.ChangeCorner(room, X, Z, vertical, corner, increment);
        sector.FixHeights(vertical);
    }

    private static DiagonalSplit SplitOf(Sector sector, SectorVerticalPart vertical)
        => vertical == SectorVerticalPart.QA ? sector.Floor.DiagonalSplit : sector.Ceiling.DiagonalSplit;

    private static void SetHeights(Sector sector, SectorVerticalPart vertical, int[] heights)
    {
        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
            sector.SetHeight(vertical, corner, heights[(int)corner] + (vertical == SectorVerticalPart.QA ? 0 : 3072));
    }

    [TestMethod]
    public void AnEdgeOfTheStepHalfDetachesIt_AndTheDiagonalCornerThatItDoesNotNameStaysAtTheApex()
    {
        Room room = CreateRoom(DiagonalSplit.XnZp);
        Sector sector = room.Sectors[X, Z];
        int apex = sector.Floor.XpZn;

        // The step half of a split at the north-west corner has the south-east corner and the diagonal corners north-east and south-west.
        Assert.IsTrue(SectorArrowEdit.Apply(room, X, Z, ArrowType.EdgeE, SectorVerticalPart.QA, 256, SurfaceHalf.Step, false));

        Assert.IsTrue(sector.Floor.StepHalfDetached);
        Assert.AreEqual(apex + 256, sector.Floor.XpZn);
        Assert.AreEqual(apex + 256, sector.Floor.GetHeight(SectorEdge.XpZp, SurfaceHalf.Step));
        Assert.AreEqual(apex, sector.Floor.GetHeight(SectorEdge.XnZn, SurfaceHalf.Step));
    }

    [TestMethod]
    public void AHalfPassesTheOtherHalfAtOneDiagonalCorner_ButNotAtBoth()
    {
        Room room = CreateRoom(DiagonalSplit.XnZp);
        Sector sector = room.Sectors[X, Z];
        int apex = sector.Floor.XpZn;
        int mainAtNorthEast = sector.Floor.XpZp, mainAtSouthWest = sector.Floor.XnZn;

        Assert.IsTrue(SectorArrowEdit.Apply(room, X, Z, ArrowType.CornerNE, SectorVerticalPart.QA, mainAtNorthEast - apex + 512, SurfaceHalf.Step, false));
        Assert.AreEqual(mainAtNorthEast + 512, sector.Floor.GetHeight(SectorEdge.XpZp, SurfaceHalf.Step));
        Assert.IsTrue(sector.Floor.HalvesCross);

        // The other corner stops at the main half, and so does the main half at the step half.
        Assert.IsTrue(SectorArrowEdit.Apply(room, X, Z, ArrowType.CornerSW, SectorVerticalPart.QA, mainAtSouthWest - apex + 512, SurfaceHalf.Step, false));
        Assert.AreEqual(mainAtSouthWest, sector.Floor.GetHeight(SectorEdge.XnZn, SurfaceHalf.Step));
        Assert.IsFalse(SectorArrowEdit.Apply(room, X, Z, ArrowType.CornerSW, SectorVerticalPart.QA, 256, SurfaceHalf.Step, false));
        Assert.IsFalse(SectorArrowEdit.Apply(room, X, Z, ArrowType.CornerSW, SectorVerticalPart.QA, -256, SurfaceHalf.Main, false));
        Assert.AreEqual(mainAtSouthWest, sector.Floor.XnZn);
    }

    [TestMethod]
    public void TwoDiagonalCornersThatMoveTogetherKeepTheirShape()
    {
        Room room = CreateRoom(DiagonalSplit.XnZp);
        Sector sector = room.Sectors[X, Z];
        sector.Floor.XnZn = sector.Floor.XpZp;
        int gap = sector.Floor.XpZp - sector.Floor.XpZn;

        // The main half is level along the diagonal, so the step half meets it at both corners at once and does not cross it.
        Assert.IsTrue(SectorArrowEdit.Apply(room, X, Z, ArrowType.DiagonalNESW, SectorVerticalPart.QA, gap + 512, SurfaceHalf.Step, false));
        Assert.AreEqual((0, 0), sector.Floor.GetStepDepth(isFloor: true));
    }

    [TestMethod]
    public void AStepHalfThatWouldNotMoveIsNotDetached()
    {
        Room room = CreateRoom(DiagonalSplit.XnZp);
        Sector sector = room.Sectors[X, Z];
        sector.Floor.XpZp = sector.Floor.XnZn = sector.Floor.XpZn;

        Assert.IsFalse(SectorArrowEdit.Apply(room, X, Z, ArrowType.DiagonalNESW, SectorVerticalPart.QA, 256, SurfaceHalf.Step, false));
        Assert.IsFalse(sector.Floor.StepHalfDetached);
    }

    [TestMethod]
    public void TheCornersOfTheOpenHalfOfADiagonalWallStopAtTheWall()
    {
        Room room = CreateRoom(DiagonalSplit.XnZp);
        Sector sector = room.Sectors[X, Z];
        sector.Type = SectorType.Wall;
        int gap = sector.Floor.XpZp - sector.Floor.XpZn;

        Assert.IsTrue(SectorArrowEdit.Apply(room, X, Z, ArrowType.CornerNE, SectorVerticalPart.QA, gap + 512, SurfaceHalf.Step, false));
        Assert.AreEqual(sector.Floor.XpZp, sector.Floor.GetHeight(SectorEdge.XpZp, SurfaceHalf.Step));
    }

    [TestMethod]
    public void TheWholeFaceOfADetachedHalfMovesItWholeUntilItMeetsTheOtherHalfAtBothEnds()
    {
        Room room = CreateRoom(DiagonalSplit.XnZp);
        Sector sector = room.Sectors[X, Z];
        int apex = sector.Floor.XpZn;
        sector.Floor.SetStepDiagonal(apex, apex + 128);
        int[] stepBefore = Heights(sector, SectorVerticalPart.QA, SurfaceHalf.Step);

        // The step half crosses the main half where they are nearest and rises until they meet at the other end, keeping its shape.
        (int atLowXEnd, int atHighXEnd) = sector.Floor.GetStepDepth(isFloor: true);
        int gap = Math.Max(atLowXEnd, atHighXEnd);
        Assert.AreNotEqual(atLowXEnd, atHighXEnd);
        Assert.IsTrue(SectorArrowEdit.Apply(room, X, Z, ArrowType.EntireFace, SectorVerticalPart.QA, gap + 1024, SurfaceHalf.Step, false));

        int[] stepAfter = Heights(sector, SectorVerticalPart.QA, SurfaceHalf.Step);

        foreach (SectorEdge corner in OwnCornersOf(DiagonalSplit.XnZp, SurfaceHalf.Step))
            Assert.AreEqual(stepBefore[(int)corner] + gap, stepAfter[(int)corner], corner.ToString());

        Assert.IsFalse(SectorArrowEdit.Apply(room, X, Z, ArrowType.EntireFace, SectorVerticalPart.QA, 256, SurfaceHalf.Step, false));
    }

    [TestMethod]
    [DataRow(SectorVerticalPart.QA)]
    [DataRow(SectorVerticalPart.WS)]
    public void TheMainHalfOfAJoinedStepMovesPastTheStepHalfAtOneEndAndStopsAtTheOther(SectorVerticalPart surface)
    {
        Room room = CreateRoom(DiagonalSplit.XnZp);
        Sector sector = room.Sectors[X, Z];
        bool isFloor = surface == SectorVerticalPart.QA;
        (int atLowXEnd, int atHighXEnd) = (isFloor ? sector.Floor : sector.Ceiling).GetStepDepth(isFloor);
        int gap = Math.Max(atLowXEnd, atHighXEnd), towardStepHalf = isFloor ? -1 : 1;

        SectorArrowEdit.Apply(room, X, Z, ArrowType.EntireFace, surface, towardStepHalf * (gap + 1024), SurfaceHalf.Main, false);

        Assert.AreEqual((atLowXEnd - gap, atHighXEnd - gap), (isFloor ? sector.Floor : sector.Ceiling).GetStepDepth(isFloor));

        int[] before = Heights(sector, surface, SurfaceHalf.Main);
        SectorArrowEdit.Apply(room, X, Z, ArrowType.EntireFace, surface, towardStepHalf * 256, SurfaceHalf.Main, false);
        CollectionAssert.AreEqual(before, Heights(sector, surface, SurfaceHalf.Main));
    }

    [TestMethod]
    public void ARaiseNamesNoCornerWhenTheArrowPointsOnlyAtTheOtherHalf()
    {
        Room room = CreateRoom(DiagonalSplit.XnZp);
        Room plainRoom = CreateRoom(DiagonalSplit.None);
        var region = new SectorRegion(new RectangleInt2(X, Z, X, Z));

        Assert.IsTrue(SectorArrowEdit.NamesAnyCorner(room, region, ArrowType.CornerNW, SectorVerticalPart.QA, otherDiagonalHalf: false));
        Assert.IsFalse(SectorArrowEdit.NamesAnyCorner(room, region, ArrowType.CornerNW, SectorVerticalPart.QA, otherDiagonalHalf: true));
        Assert.IsTrue(SectorArrowEdit.NamesAnyCorner(room, region, ArrowType.CornerSE, SectorVerticalPart.QA, otherDiagonalHalf: true));

        // A surface with no split has no step half for the keys of the other diagonal half to move.
        Assert.IsFalse(SectorArrowEdit.NamesAnyCorner(plainRoom, region, ArrowType.EdgeN, SectorVerticalPart.QA, otherDiagonalHalf: true));
        Assert.IsTrue(SectorArrowEdit.NamesAnyCorner(plainRoom, region, ArrowType.EntireFace, SectorVerticalPart.QA, otherDiagonalHalf: true));
    }

    // A sector whose main halves are far from their step halves, so that no limit stops an edit by 256: the floor's main corners stand high above its apex, the ceiling's low under
    // its apex, and every corner has a height of its own.
    private static Room CreateRoom(DiagonalSplit split)
    {
        var room = new Room(Level.CreateSimpleLevel(), 4, 4, Vector3.One);
        Sector sector = room.Sectors[X, Z];
        sector.Type = SectorType.Floor;
        sector.Floor.DiagonalSplit = split;
        sector.Ceiling.DiagonalSplit = split;
        SectorEdge? apex = split == DiagonalSplit.None ? null : split.GetApex();

        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
        {
            bool isApex = corner == apex;
            sector.Floor.SetHeight(corner, isApex ? 0 : 1024 + 128 * (int)corner);
            sector.Ceiling.SetHeight(corner, isApex ? 4096 : 2560 + 128 * (int)corner);
        }

        return room;
    }

    private static int[] Heights(Sector sector, SectorVerticalPart vertical, SurfaceHalf half)
    {
        SectorSurface surface = vertical == SectorVerticalPart.QA ? sector.Floor : sector.Ceiling;
        return [.. Enumerable.Range(0, (int)SectorEdge.Count).Select(corner => surface.GetHeight((SectorEdge)corner, half))];
    }

    // The corner at the right angle of a half, which only that half has.
    private static IEnumerable<SectorEdge> OwnCornersOf(DiagonalSplit split, SurfaceHalf half)
        => [split.GetOwnCorner(half)];
}
