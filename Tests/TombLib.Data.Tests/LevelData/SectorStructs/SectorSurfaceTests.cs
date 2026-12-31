using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData.SectorStructs;

/// <summary>
/// The two halves of a diagonally split surface: the step half is flat at the apex until it gets heights of its own at the two diagonal corners, and
/// every reader of the surface (edges, triangles, extremes, slope, clicks, rotation) sees those heights. The corner tables here are written out by hand
/// from the shape of a sector, so they check the surface against the geometry rather than against itself.
/// </summary>
[TestClass]
public class SectorSurfaceTests
{
    private const int Click = 256;

    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

    // The corner opposite the corner a split is named after: the only corner of the step half that is not on the diagonal.
    private static readonly Dictionary<DiagonalSplit, SectorEdge> s_apex = new()
    {
        [DiagonalSplit.XnZp] = SectorEdge.XpZn,
        [DiagonalSplit.XpZp] = SectorEdge.XnZn,
        [DiagonalSplit.XpZn] = SectorEdge.XnZp,
        [DiagonalSplit.XnZn] = SectorEdge.XpZp
    };

    // The corner a split is named after: the only corner of the main half that is not on the diagonal.
    private static readonly Dictionary<DiagonalSplit, SectorEdge> s_named = new()
    {
        [DiagonalSplit.XnZp] = SectorEdge.XnZp,
        [DiagonalSplit.XpZp] = SectorEdge.XpZp,
        [DiagonalSplit.XpZn] = SectorEdge.XpZn,
        [DiagonalSplit.XnZn] = SectorEdge.XnZn
    };

    // The two corners on the diagonal, the corner with the lower X first.
    private static readonly Dictionary<DiagonalSplit, (SectorEdge Low, SectorEdge High)> s_diagonal = new()
    {
        [DiagonalSplit.XnZp] = (SectorEdge.XnZn, SectorEdge.XpZp),
        [DiagonalSplit.XpZn] = (SectorEdge.XnZn, SectorEdge.XpZp),
        [DiagonalSplit.XpZp] = (SectorEdge.XnZp, SectorEdge.XpZn),
        [DiagonalSplit.XnZn] = (SectorEdge.XnZp, SectorEdge.XpZn)
    };

    private static readonly (Direction Side, SectorEdge First, SectorEdge Second)[] s_edges =
    [
        (Direction.PositiveZ, SectorEdge.XnZp, SectorEdge.XpZp),
        (Direction.PositiveX, SectorEdge.XpZp, SectorEdge.XpZn),
        (Direction.NegativeZ, SectorEdge.XpZn, SectorEdge.XnZn),
        (Direction.NegativeX, SectorEdge.XnZn, SectorEdge.XnZp)
    ];

    private static readonly SectorEdge[] s_corners = [SectorEdge.XnZp, SectorEdge.XpZp, SectorEdge.XpZn, SectorEdge.XnZn];

    [TestMethod]
    public void AStepHalfWithoutHeightsOfItsOwnIsFlatAtTheApex()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            SectorSurface surface = Distinct(split);
            int apex = surface.GetHeight(s_apex[split]);

            Assert.IsFalse(surface.StepHalfDetached, $"{split}: a new surface has no step heights of its own.");
            Assert.AreEqual((apex, apex), surface.GetStepDiagonal(), $"{split}: the step half reads the apex at both diagonal corners.");

            foreach ((SectorEdge corner, int height) in surface.GetTriangle(SurfaceHalf.Step))
                Assert.AreEqual(apex, height, $"{split}: corner {corner} of the step triangle.");

            foreach (SectorEdge corner in s_corners)
                Assert.AreEqual(surface.GetHeight(corner), surface.GetHeight(corner, SurfaceHalf.Main), $"{split}: the main half reads the stored corner {corner}.");
        }
    }

    [TestMethod]
    public void TheHalvesCrossWhenTheRisesAtTheTwoEndsPointInOppositeDirections()
    {
        (int AtLow, int AtHigh, bool Crosses)[] rises = [(1, 2, false), (-1, -2, false), (0, 1, false), (-1, 0, false), (0, 0, false), (1, -1, true), (-3, 1, true)];

        foreach (DiagonalSplit split in s_splits)
        {
            foreach ((int atLow, int atHigh, bool crosses) in rises)
            {
                SectorSurface surface = Distinct(split);
                (SectorEdge low, SectorEdge high) = s_diagonal[split];
                surface.SetStepDiagonal(surface.GetHeight(low) + (atLow * Click), surface.GetHeight(high) + (atHigh * Click));

                Assert.AreEqual((atLow * Click, atHigh * Click), surface.GetStepRise(), $"{split}");
                Assert.AreEqual(crosses, surface.HalvesCross, $"{split}: {atLow} and {atHigh} clicks.");
            }
        }

        Assert.IsFalse(Distinct(DiagonalSplit.None).HalvesCross, "A surface with no diagonal split has no halves.");
    }

    [TestMethod]
    public void TheExtremesOfAStepHalfWithoutHeightsOfItsOwnAreTheOldOnes()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            SectorSurface surface = Distinct(split);
            int apex = surface.GetHeight(s_apex[split]);
            (SectorEdge low, SectorEdge high) = s_diagonal[split];

            Assert.AreEqual(Click, surface.Min, $"{split}: the lowest stored corner.");
            Assert.AreEqual(4 * Click, surface.Max, $"{split}: the highest stored corner.");
            Assert.AreEqual(Math.Min(surface.GetHeight(low), apex), surface.GetActualMin(low), $"{split}: the low end of the diagonal.");
            Assert.AreEqual(Math.Max(surface.GetHeight(high), apex), surface.GetActualMax(high), $"{split}: the high end of the diagonal.");
            Assert.AreEqual(surface.GetHeight(s_apex[split]), surface.GetActualMin(s_apex[split]), $"{split}: the apex has one height.");
        }
    }

    [TestMethod]
    public void SettingADiagonalCornerOfTheStepHalfDetachesItAndLeavesEveryOtherPointWhereItWas()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            SectorSurface surface = Distinct(split);
            SectorSurface before = surface;
            int apex = surface.GetHeight(s_apex[split]);
            (SectorEdge low, SectorEdge high) = s_diagonal[split];

            surface.SetHeight(low, SurfaceHalf.Step, -3 * Click);

            Assert.IsTrue(surface.StepHalfDetached, $"{split}: the step half has heights of its own.");
            Assert.AreEqual(-3 * Click, surface.GetHeight(low, SurfaceHalf.Step), $"{split}: the corner that was set.");
            Assert.AreEqual(apex, surface.GetHeight(high, SurfaceHalf.Step), $"{split}: the other diagonal corner of the step half stays at the apex.");

            foreach (SectorEdge corner in s_corners)
                Assert.AreEqual(before.GetHeight(corner), surface.GetHeight(corner), $"{split}: the stored corner {corner} does not move.");
        }
    }

    [TestMethod]
    public void TheApexOfTheStepHalfAndTheCornersOfTheMainHalfAreTheStoredCorners()
    {
        SectorSurface surface = Distinct(DiagonalSplit.XpZn);
        surface.SetStepDiagonal(-Click, -2 * Click);

        surface.SetHeight(SectorEdge.XnZp, SurfaceHalf.Step, 9 * Click);
        surface.SetHeight(SectorEdge.XpZp, SurfaceHalf.Main, 7 * Click);

        Assert.AreEqual(9 * Click, surface.XnZp, "The apex is the stored corner.");
        Assert.AreEqual(7 * Click, surface.XpZp, "The main half's diagonal corner is the stored corner.");
        Assert.AreEqual((-Click, -2 * Click), surface.GetStepDiagonal(), "The step half's own diagonal corners do not follow either.");
    }

    [TestMethod]
    public void TheStepHalfHasNoCornerOfTheMainHalfAndASurfaceWithoutASplitHasNoStepHalf()
    {
        SectorSurface split = Distinct(DiagonalSplit.XpZn);
        SectorSurface plain = Distinct(DiagonalSplit.None);

        Assert.ThrowsException<ArgumentException>(() => split.SetHeight(SectorEdge.XpZn, SurfaceHalf.Step, 0));
        Assert.ThrowsException<InvalidOperationException>(() => plain.SetHeight(SectorEdge.XnZp, SurfaceHalf.Step, 0));
        Assert.ThrowsException<InvalidOperationException>(() => plain.GetTriangle(SurfaceHalf.Main));
        Assert.ThrowsException<InvalidOperationException>(() => plain.GetStepDiagonal());

        plain.SetStepDiagonal(-Click, -Click);

        Assert.IsFalse(plain.StepHalfDetached, "Step heights count only while the surface has a diagonal split.");
        Assert.AreEqual(Click, plain.Min, "Step heights of a surface without a split are not part of it.");
    }

    [TestMethod]
    public void EachCardinalEdgeReadsTheHalfItBelongsTo()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            SectorSurface surface = Distinct(split);
            (SectorEdge low, SectorEdge high) = s_diagonal[split];
            surface.SetStepDiagonal(-Click, -2 * Click);

            foreach ((Direction side, SectorEdge first, SectorEdge second) in s_edges)
            {
                bool isStepEdge = first == s_apex[split] || second == s_apex[split];

                Assert.AreEqual(isStepEdge ? SurfaceHalf.Step : SurfaceHalf.Main, surface.HalfOf(side), $"{split}: the edge {side}.");

                foreach (SectorEdge corner in new[] { first, second })
                {
                    int expected = !isStepEdge || corner == s_apex[split]
                        ? surface.GetHeight(corner)
                        : corner == low ? -Click : -2 * Click;

                    Assert.AreEqual(expected, surface.GetEdgeHeight(side, corner), $"{split}: the corner {corner} seen from the edge {side}.");
                }
            }

            Assert.ThrowsException<ArgumentException>(() => surface.GetEdgeHeight(Direction.PositiveZ, SectorEdge.XpZn));
        }
    }

    [TestMethod]
    public void TheTrianglesOfTheHalvesAreTheOnesTheRoomGeometryDraws()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (bool floor in new[] { true, false })
            {
                var builder = new LevelBuilder(TRVersion.Game.TombEngine);
                RoomBuilder room = builder.AddRoom("Room", 4, 4, ceiling: 16 * Click);

                if (floor)
                    room.FloorCorners(1, 1, 4 * Click, 3 * Click, 2 * Click, Click, split);
                else
                    room.CeilingCorners(1, 1, 12 * Click, 11 * Click, 10 * Click, 9 * Click, split);

                builder.Build();

                Sector sector = room.Room.Sectors[1, 1];
                SectorSurface surface = floor ? sector.Floor : sector.Ceiling;

                foreach (SectorFace face in floor ? new[] { SectorFace.Floor, SectorFace.Floor_Triangle2 } : new[] { SectorFace.Ceiling, SectorFace.Ceiling_Triangle2 })
                {
                    SurfaceHalf half = surface.HalfOf(face);
                    float[] drawn = DrawnHeights(room.Room, face);
                    float[] modelled = surface.GetTriangle(half).Select(point => (float)point.Height).Order().ToArray();

                    CollectionAssert.AreEqual(modelled, drawn, $"{split}, {face}: the {half} half.");
                }
            }
        }
    }

    [TestMethod]
    public void TheExtremesAndTheSlopeOfASurfaceSeeTheStepHalf()
    {
        SectorSurface surface = new() { DiagonalSplit = DiagonalSplit.XpZn };

        Assert.IsFalse(surface.HasSlope(Sector.SlopeCalculationMode.Legacy), "A flat surface.");

        surface.SetStepDiagonal(0, 0);
        Assert.IsFalse(surface.HasSlope(Sector.SlopeCalculationMode.Legacy), "A step half with heights of its own that is still flat.");

        surface.SetHeight(SectorEdge.XnZn, SurfaceHalf.Step, -4 * Click);

        Assert.AreEqual(-4 * Click, surface.Min, "The lowest point is on the step half.");
        Assert.AreEqual(0, surface.Max);
        Assert.AreEqual(-4 * Click, surface.GetActualMin(SectorEdge.XnZn), "The low end of the diagonal has two heights.");
        Assert.AreEqual(0, surface.GetActualMax(SectorEdge.XnZn));
        Assert.IsTrue(surface.HasSlope(Sector.SlopeCalculationMode.Legacy), "The step half tilts four clicks over the sector.");

        surface.SetHeight(SectorEdge.XnZn, SurfaceHalf.Step, -2 * Click);
        Assert.IsFalse(surface.HasSlope(Sector.SlopeCalculationMode.Legacy), "Two clicks over a sector is walkable.");

        surface.SetHeight(SectorEdge.XpZp, SurfaceHalf.Step, 3 * Click);
        Assert.AreEqual(3 * Click, surface.Max, "The highest point is on the step half.");
        Assert.IsTrue(surface.HasSlope(Sector.SlopeCalculationMode.Legacy), "The step half tilts three clicks between the apex and the high end of the diagonal.");
    }

    [TestMethod]
    public void JoiningTheStepHalfMakesItFlatAtTheApexAgain()
    {
        SectorSurface surface = Distinct(DiagonalSplit.XnZn);
        SectorSurface flat = surface;

        surface.SetStepDiagonal(-Click, -2 * Click);
        surface.JoinStepHalf();

        Assert.IsFalse(surface.StepHalfDetached);
        Assert.AreEqual(flat, surface, "A joined surface is the surface it was before the step half got heights of its own.");
    }

    [TestMethod]
    public void MovingASurfaceMovesItsDetachedStepHalfWithIt()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            SectorSurface surface = Distinct(split);
            surface.SetStepDiagonal(-Click, -2 * Click);
            SectorSurface before = surface;

            surface.Offset(3 * Click);

            Assert.IsTrue(surface.StepHalfDetached, $"{split}: the step half stays detached.");

            foreach (SectorEdge corner in s_corners)
            {
                Assert.AreEqual(before.GetHeight(corner, SurfaceHalf.Main) + 3 * Click, surface.GetHeight(corner, SurfaceHalf.Main), $"{split}: the main half at {corner}.");

                if (corner != s_named[split])
                    Assert.AreEqual(before.GetHeight(corner, SurfaceHalf.Step) + 3 * Click, surface.GetHeight(corner, SurfaceHalf.Step), $"{split}: the step half at {corner}.");
            }
        }
    }

    [TestMethod]
    public void MovingASurfaceKeepsAFlatStepFlatAndMovingItBackGivesTheSurfaceBack()
    {
        SectorSurface surface = Distinct(DiagonalSplit.XpZn);
        SectorSurface before = surface;

        surface.Offset(-2 * Click);

        Assert.IsFalse(surface.StepHalfDetached);
        Assert.AreEqual((2 * Click, 2 * Click), surface.GetStepDiagonal(), "The flat step follows its apex, which moved from 4 clicks to 2.");

        surface.Offset(2 * Click);

        Assert.AreEqual(before, surface);
    }

    [TestMethod]
    public void OffsetsMoveBothHalvesAtEachCornerTheyHave()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (bool detached in new[] { false, true })
            {
                var surface = new SectorSurface { XnZp = Click, XpZp = 2 * Click, XpZn = 3 * Click, XnZn = 5 * Click, DiagonalSplit = split };
                var offsets = new SectorSurface { XnZp = 7 * Click, XpZp = 11 * Click, XpZn = 13 * Click, XnZn = 17 * Click };

                if (detached)
                    surface.SetStepDiagonal(19 * Click, 23 * Click);

                SectorSurface moved = surface.WithOffsets(offsets);
                Assert.AreEqual(split, moved.DiagonalSplit);

                foreach (SectorEdge corner in s_corners)
                {
                    foreach (SurfaceHalf half in Enum.GetValues<SurfaceHalf>())
                        Assert.AreEqual(surface.GetHeight(corner, half) + offsets.GetHeight(corner), moved.GetHeight(corner, half), $"{split}, detached {detached}, {corner} of {half}");
                }
            }
        }
    }

    [TestMethod]
    public void AFlatStepHalfStaysFlatUnderOffsetsThatAreTheSameAtItsThreeCorners()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            var surface = new SectorSurface { XnZp = Click, XpZp = 2 * Click, XpZn = 3 * Click, XnZn = 5 * Click, DiagonalSplit = split };
            var offsets = new SectorSurface { XnZp = Click, XpZp = Click, XpZn = Click, XnZn = Click };
            offsets.SetHeight(s_named[split], 9 * Click);

            Assert.IsFalse(surface.WithOffsets(offsets).StepHalfDetached, split.ToString());
            Assert.IsFalse(surface.WithOffsets(default).StepHalfDetached, split.ToString());
        }
    }

    [TestMethod]
    public void OffsetsDoNotTurnTheDirectionOfTheSplit()
    {
        SectorSurface[] shapes = [default, new() { XnZp = Click }, new() { XpZp = Click }, new() { XnZp = Click, XpZn = 2 * Click }, new() { XnZn = -Click, XpZp = Click }];

        foreach (SectorSurface surface in shapes)
        {
            foreach (SectorSurface offsets in shapes)
            {
                foreach (bool toggled in new[] { false, true })
                {
                    SectorSurface drawn = surface with { SplitDirectionToggled = toggled };
                    Assert.AreEqual(drawn.SplitDirectionIsXEqualsZ, drawn.WithOffsets(offsets).SplitDirectionIsXEqualsZ);
                }
            }
        }
    }

    [TestMethod]
    public void TheCornerOfEachHalfAndTheHalfOfEachFaceDependOnlyOnTheSplit()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            Assert.AreEqual(s_apex[split], split.GetOwnCorner(SurfaceHalf.Step), $"{split}: the step half's own corner is the apex.");
            Assert.AreEqual(s_named[split], split.GetOwnCorner(SurfaceHalf.Main), $"{split}: the main half's own corner is the one the split names.");

            SectorSurface surface = Distinct(split);

            foreach (SectorFace face in new[] { SectorFace.Floor, SectorFace.Floor_Triangle2, SectorFace.Ceiling, SectorFace.Ceiling_Triangle2 })
            {
                Assert.AreEqual(surface.HalfOf(face), split.GetHalfOf(face), $"{split}, {face}.");
                Assert.AreEqual(face, surface.FaceOf(surface.HalfOf(face), face.IsFloor()), $"{split}, {face}: the face of its half.");
            }
        }

        Assert.AreEqual(SurfaceHalf.Main, new SectorSurface().HalfOf(SectorFace.Floor_Triangle2), "Both faces of a surface without a split are the main half.");
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => DiagonalSplit.None.GetHalfOf(SectorFace.Floor));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => new SectorSurface().HalfOf(SectorFace.Wall_PositiveX_QA));
        Assert.AreEqual(SectorFace.Ceiling, new SectorSurface().FaceOf(SurfaceHalf.Main, isFloor: false), "An even surface without a split draws the first face only.");
        Assert.ThrowsException<InvalidOperationException>(() => new SectorSurface().FaceOf(SurfaceHalf.Step, isFloor: true));
    }

    [TestMethod]
    public void FlatteningASurfaceFlattensItsStepHalf()
    {
        SectorSurface surface = Distinct(DiagonalSplit.XpZp);
        surface.SetStepDiagonal(-Click, -2 * Click);

        surface.SetHeight(5 * Click);

        Assert.AreEqual((5 * Click, 5 * Click), surface.GetStepDiagonal());
        Assert.AreEqual(5 * Click, surface.Min);
        Assert.AreEqual(5 * Click, surface.Max);
    }

    [TestMethod]
    public void TheStepHalfInClicksIsTheStepHalfInWorldUnits()
    {
        SectorSurface surface = Distinct(DiagonalSplit.XnZp);
        surface.SetStepDiagonal(-Click, -3 * Click);

        SectorSurface clicks = surface.WorldToClicks();

        Assert.IsTrue(clicks.StepHalfDetached);
        Assert.AreEqual((-1, -3), clicks.GetStepDiagonal());
    }

    [TestMethod]
    public void EveryRotationAndMirrorMovesTheStepHalfWithTheCornersItIsAt()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (RectTransformation transformation in AllTransformations())
            {
                SectorSurface before = Distinct(split);
                before.SetStepDiagonal(-Click, -2 * Click);

                SectorSurface after = before;
                after.Transform(transformation);

                string name = $"{split}, mirror {transformation.MirrorX}, {transformation.QuadrantRotation} quarter turns";

                Assert.AreEqual(Image(s_apex[split], transformation), s_apex[after.DiagonalSplit], name + ": the apex.");
                Assert.IsTrue(after.StepHalfDetached, name);

                foreach (SectorEdge corner in s_corners)
                {
                    SectorEdge image = Image(corner, transformation);

                    Assert.AreEqual(before.GetHeight(corner, SurfaceHalf.Main), after.GetHeight(image, SurfaceHalf.Main), $"{name}: the main half at {corner}.");
                    Assert.AreEqual(before.GetHeight(corner, SurfaceHalf.Step), after.GetHeight(image, SurfaceHalf.Step), $"{name}: the step half at {corner}.");
                }
            }
        }
    }

    [TestMethod]
    public void FourQuarterTurnsOrTwoMirrorsGiveTheSurfaceBack()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            SectorSurface original = Distinct(split);
            original.SetStepDiagonal(-Click, -2 * Click);

            SectorSurface turned = original;
            SectorSurface mirrored = original;

            for (int i = 0; i < 4; i++)
                turned.Transform(new RectTransformation { QuadrantRotation = 1 });

            for (int i = 0; i < 2; i++)
                mirrored.Transform(new RectTransformation { MirrorX = true });

            Assert.AreEqual(original, turned, $"{split}: four quarter turns.");
            Assert.AreEqual(original, mirrored, $"{split}: two mirrors.");
        }
    }

    /// <summary>A surface with a different height at each corner: one to four clicks.</summary>
    private static SectorSurface Distinct(DiagonalSplit split)
        => new() { XnZp = 4 * Click, XpZp = 3 * Click, XpZn = 2 * Click, XnZn = Click, DiagonalSplit = split };

    private static IEnumerable<RectTransformation> AllTransformations()
    {
        foreach (bool mirror in new[] { false, true })
        {
            for (int turns = 0; turns < 4; turns++)
                yield return new RectTransformation { MirrorX = mirror, QuadrantRotation = turns };
        }
    }

    /// <summary>
    /// Where a corner goes: a transformation mirrors on X first (X changes sign) and then turns counterclockwise, seen with Z up, a quarter at a time
    /// (the corner at positive X and negative Z goes to positive X and positive Z).
    /// </summary>
    private static SectorEdge Image(SectorEdge corner, RectTransformation transformation)
    {
        int x = corner is SectorEdge.XpZp or SectorEdge.XpZn ? 1 : -1;
        int z = corner is SectorEdge.XnZp or SectorEdge.XpZp ? 1 : -1;

        if (transformation.MirrorX)
            x = -x;

        for (int i = 0; i < transformation.QuadrantRotation; i++)
            (x, z) = (-z, x);

        return (x, z) switch
        {
            (-1, 1) => SectorEdge.XnZp,
            (1, 1) => SectorEdge.XpZp,
            (1, -1) => SectorEdge.XpZn,
            _ => SectorEdge.XnZn
        };
    }

    /// <summary>The heights of the vertices the room geometry drew for a face of the sector at (1, 1), lowest first.</summary>
    private static float[] DrawnHeights(Room room, SectorFace face)
    {
        return room.Drawn.PositionsOf(new FaceId(1, 1, face)).Select(vertex => vertex.Y).Order().ToArray();
    }
}
