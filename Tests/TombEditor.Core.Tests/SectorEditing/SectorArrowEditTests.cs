using System.Numerics;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;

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
    public void AHalfDoesNotPassTheOtherHalfAtADiagonalCorner_AndAnEditThatMovesNothingLeavesTheStepJoined()
    {
        Room room = CreateRoom(DiagonalSplit.XnZp);
        Sector sector = room.Sectors[X, Z];
        int apex = sector.Floor.XpZn;
        int mainAtNorthEast = sector.Floor.XpZp;

        // A floor's step half stays at or below its main half: it rises to the main half and no further.
        Assert.IsTrue(SectorArrowEdit.Apply(room, X, Z, ArrowType.CornerNE, SectorVerticalPart.QA, mainAtNorthEast - apex + 512, SurfaceHalf.Step, false));
        Assert.AreEqual(mainAtNorthEast, sector.Floor.GetHeight(SectorEdge.XpZp, SurfaceHalf.Step));

        Assert.IsFalse(SectorArrowEdit.Apply(room, X, Z, ArrowType.CornerNE, SectorVerticalPart.QA, 256, SurfaceHalf.Step, false));
        Assert.AreEqual(mainAtNorthEast, sector.Floor.GetHeight(SectorEdge.XpZp, SurfaceHalf.Step));

        // The main half lowers to the step half and no further.
        Assert.IsFalse(SectorArrowEdit.Apply(room, X, Z, ArrowType.CornerNE, SectorVerticalPart.QA, -256, SurfaceHalf.Main, false));
        Assert.AreEqual(mainAtNorthEast, sector.Floor.XpZp);

        // A step half that would not move is not detached.
        Room joinedRoom = CreateRoom(DiagonalSplit.XnZp);
        Sector joined = joinedRoom.Sectors[X, Z];
        joined.Floor.XpZp = joined.Floor.XpZn;

        Assert.IsFalse(SectorArrowEdit.Apply(joinedRoom, X, Z, ArrowType.CornerNE, SectorVerticalPart.QA, 256, SurfaceHalf.Step, false));
        Assert.IsFalse(joined.Floor.StepHalfDetached);
    }

    [TestMethod]
    public void TheWholeFaceOfADetachedHalfMovesItWholeUntilItMeetsTheOtherHalf()
    {
        Room room = CreateRoom(DiagonalSplit.XnZp);
        Sector sector = room.Sectors[X, Z];
        int apex = sector.Floor.XpZn;
        sector.Floor.SetStepDiagonal(apex, apex + 128);
        int[] stepBefore = Heights(sector, SectorVerticalPart.QA, SurfaceHalf.Step);

        // The step half rises until it meets the main half at the diagonal corner where they are nearest, keeping its shape.
        int lowestGap = Math.Min(sector.Floor.XpZp - sector.Floor.GetHeight(SectorEdge.XpZp, SurfaceHalf.Step), sector.Floor.XnZn - sector.Floor.GetHeight(SectorEdge.XnZn, SurfaceHalf.Step));
        Assert.IsTrue(SectorArrowEdit.Apply(room, X, Z, ArrowType.EntireFace, SectorVerticalPart.QA, lowestGap + 1024, SurfaceHalf.Step, false));

        int[] stepAfter = Heights(sector, SectorVerticalPart.QA, SurfaceHalf.Step);

        foreach (SectorEdge corner in OwnCornersOf(DiagonalSplit.XnZp, SurfaceHalf.Step))
            Assert.AreEqual(stepBefore[(int)corner] + lowestGap, stepAfter[(int)corner], corner.ToString());

        Assert.IsFalse(SectorArrowEdit.Apply(room, X, Z, ArrowType.EntireFace, SectorVerticalPart.QA, 256, SurfaceHalf.Step, false));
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
