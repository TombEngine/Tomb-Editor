using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData.Instances;

/// <summary>
/// The diagonal that a ghost block has of its own: how it is set, turned and removed, which handles move which offsets, and the collision that comes out of it over every kind of drawn sector.
/// </summary>
[TestClass]
public class GhostBlockDiagonalTests
{
    private const int Click = Level.FullClickHeight;

    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];
    private static readonly SectorEdge[] s_corners = [SectorEdge.XnZp, SectorEdge.XpZp, SectorEdge.XpZn, SectorEdge.XnZn];

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ANewStepHasItsMainHalfAtTheExtremeCornerWithTheOffsetThere(bool floor)
    {
        int sign = floor ? 1 : -1;

        foreach (DiagonalSplit split in s_splits)
        {
            var offsets = new SectorSurface();
            offsets.SetHeight(split.GetMainCorner(), 3 * sign * Click);
            offsets.SetHeight(split.GetApex(), sign * Click);
            GhostBlockInstance ghostBlock = Place(static _ => { }, offsets, offsets);

            ghostBlock.SetDiagonalStep(floor);

            SectorSurface step = floor ? ghostBlock.Floor : ghostBlock.Ceiling;
            Assert.AreEqual(split, step.DiagonalSplit);
            AssertHalf(step, SurfaceHalf.Main, 3 * sign, 3 * sign, 3 * sign);
            AssertHalf(step, SurfaceHalf.Step, sign, sign, sign);
            Assert.AreEqual(offsets, floor ? ghostBlock.Ceiling : ghostBlock.Floor, "The other surface stays.");
            Assert.IsFalse(ghostBlock.HasWallHalf);
        }
    }

    [TestMethod]
    [DataRow(true, 1)]
    [DataRow(false, -1)]
    public void ANewStepOfLevelOffsetsIsOneClick(bool floor, int clicks)
    {
        GhostBlockInstance ghostBlock = Place(static _ => { }, default, default);

        ghostBlock.SetDiagonalStep(floor);

        SectorSurface step = floor ? ghostBlock.Floor : ghostBlock.Ceiling;
        Assert.AreEqual(DiagonalSplit.XnZp, step.DiagonalSplit);
        AssertHalf(step, SurfaceHalf.Main, clicks, clicks, clicks);
        AssertHalf(step, SurfaceHalf.Step, 0, 0, 0);
    }

    [TestMethod]
    public void TheNextPressTurnsAStepOrAWallByAQuarter_AndFourOfThemBringItBack()
    {
        GhostBlockInstance ghostBlock = Place(static _ => { }, default, default);
        ghostBlock.SetDiagonalStep(floor: true);
        SectorSurface step = ghostBlock.Floor;
        var seen = new HashSet<DiagonalSplit>();

        for (int i = 0; i < 4; i++)
        {
            Assert.IsTrue(seen.Add(ghostBlock.Floor.DiagonalSplit));
            ghostBlock.SetDiagonalStep(floor: true);
        }

        Assert.AreEqual(step, ghostBlock.Floor);

        ghostBlock.SetDiagonalWall();
        Assert.AreEqual(step.DiagonalSplit, ghostBlock.Ceiling.DiagonalSplit, "The wall takes the half of the step.");
        ghostBlock.SetDiagonalWall();
        Assert.IsTrue(ghostBlock.HasWallHalf);
        Assert.AreEqual(ghostBlock.Floor.DiagonalSplit, ghostBlock.Ceiling.DiagonalSplit);
        Assert.AreNotEqual(step.DiagonalSplit, ghostBlock.Floor.DiagonalSplit);
    }

    [TestMethod]
    public void AStepInPlaceOfAWallKeepsItsDiagonal_AndRemovingTheDiagonalLeavesTheFourCorners()
    {
        GhostBlockInstance ghostBlock = Place(static _ => { }, new SectorSurface { XpZn = Click }, default);
        ghostBlock.SetDiagonalWall();
        Assert.AreEqual(DiagonalSplit.XpZn, ghostBlock.Floor.DiagonalSplit);
        SectorSurface floor = ghostBlock.Floor;

        ghostBlock.SetDiagonalStep(floor: false);
        Assert.IsFalse(ghostBlock.HasWallHalf);
        Assert.AreEqual(floor, ghostBlock.Floor, "The other surface keeps its diagonal and its offsets.");
        Assert.AreEqual(DiagonalSplit.XpZn, ghostBlock.Ceiling.DiagonalSplit);
        AssertHalf(ghostBlock.Ceiling, SurfaceHalf.Main, -1, -1, -1);

        ghostBlock.RemoveDiagonal();
        Assert.IsFalse(ghostBlock.HasDiagonal);
        Assert.AreEqual(new SectorSurface { XpZn = Click }, ghostBlock.Floor);
        Assert.AreEqual(new SectorSurface { XpZn = -Click, XnZn = -Click, XpZp = -Click }, ghostBlock.Ceiling);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheDiagonalOfOneSurfaceIsRemovedAlone_AndAWallFromBoth(bool floor)
    {
        SectorSurface corners = new() { XnZp = Click, XpZp = 2 * Click, XpZn = 3 * Click, XnZn = 4 * Click };
        GhostBlockInstance ghostBlock = Place(static _ => { }, corners, corners);

        ghostBlock.SetDiagonalWall();
        ghostBlock.RemoveDiagonal(floor);

        Assert.IsFalse(ghostBlock.HasWallHalf || ghostBlock.HasDiagonal);
        Assert.AreEqual(corners, ghostBlock.Floor);
        Assert.AreEqual(corners, ghostBlock.Ceiling);

        ghostBlock.SetDiagonalStep(floor: true);
        ghostBlock.SetDiagonalStep(floor: false);
        SectorSurface other = floor ? ghostBlock.Ceiling : ghostBlock.Floor;
        ghostBlock.RemoveDiagonal(floor);

        Assert.AreEqual(DiagonalSplit.None, (floor ? ghostBlock.Floor : ghostBlock.Ceiling).DiagonalSplit);
        Assert.AreEqual(other, floor ? ghostBlock.Ceiling : ghostBlock.Floor, "The step of the other surface stays.");

        // The wall takes the diagonal of the step that is left and hides one half of it.
        ghostBlock.SetDiagonalWall();
        ghostBlock.RemoveDiagonal(floor);

        Assert.IsFalse(ghostBlock.HasWallHalf);
        Assert.AreEqual(other, floor ? ghostBlock.Ceiling : ghostBlock.Floor, "The step comes back when the wall is gone.");
    }

    [TestMethod]
    public void EachHalfHasThreeHandles_AndAWallHalfHasNone()
    {
        GhostBlockInstance ghostBlock = Place(static _ => { }, default, default);
        Assert.AreEqual(4, ghostBlock.GetHandles(floor: true).Count());

        ghostBlock.SetDiagonalStep(floor: true);
        Assert.AreEqual(3, ghostBlock.GetHandles(floor: true).Count(static handle => handle.Half == SurfaceHalf.Main));
        Assert.AreEqual(3, ghostBlock.GetHandles(floor: true).Count(static handle => handle.Half == SurfaceHalf.Step));
        Assert.AreEqual(4, ghostBlock.GetHandles(floor: false).Count());

        // The six handles stand in six places.
        Assert.AreEqual(6, ghostBlock.GetHandles(floor: true).Select(handle => ghostBlock.GetHandlePosition(true, handle.Corner, handle.Half) * new Vector3(1, 0, 1)).Distinct().Count());

        ghostBlock.SetDiagonalWall();

        foreach (bool floor in new[] { true, false })
            CollectionAssert.AreEqual(new[] { SurfaceHalf.Step, SurfaceHalf.Step, SurfaceHalf.Step }, ghostBlock.GetHandles(floor).Select(static handle => handle.Half).ToArray());
    }

    [TestMethod]
    public void AHandleMovesItsCornerOfItsHalf_AndWithoutOneTheHalfOrTheWholeSurfaceMoves()
    {
        GhostBlockInstance ghostBlock = Place(static _ => { }, default, default);
        ghostBlock.SetDiagonalStep(floor: true);

        ghostBlock.SelectHandle(true, SectorEdge.XnZn, SurfaceHalf.Step);
        Assert.AreEqual(SectorEdge.XnZn, ghostBlock.SelectedCorner);
        ghostBlock.Move(Click);
        AssertHalf(ghostBlock.Floor, SurfaceHalf.Step, 0, 1, 0);
        AssertHalf(ghostBlock.Floor, SurfaceHalf.Main, 1, 1, 1);

        ghostBlock.SelectHandle(true, SectorEdge.XnZn, SurfaceHalf.Main);
        ghostBlock.Move(2 * Click);
        AssertHalf(ghostBlock.Floor, SurfaceHalf.Main, 1, 3, 1);

        Assert.IsTrue(ghostBlock.MoveHalf(Click, floor: true, SurfaceHalf.Step), "The other half moves as a whole.");
        AssertHalf(ghostBlock.Floor, SurfaceHalf.Step, 1, 2, 1);

        ghostBlock.SelectedCorner = null;
        ghostBlock.Move(-Click);
        AssertHalf(ghostBlock.Floor, SurfaceHalf.Main, 0, 2, 0);
        AssertHalf(ghostBlock.Floor, SurfaceHalf.Step, 0, 1, 0);

        Assert.IsFalse(ghostBlock.MoveHalf(Click, floor: false, SurfaceHalf.Step), "The ceiling has no step.");
        Assert.IsTrue(ghostBlock.MoveHalf(Click, floor: false, SurfaceHalf.Main));
        Assert.AreEqual(new SectorSurface { XnZp = Click, XpZp = Click, XpZn = Click, XnZn = Click }, ghostBlock.Ceiling);
    }

    [TestMethod]
    public void BesideAWallHalfOnlyTheOpenHalfMoves()
    {
        GhostBlockInstance ghostBlock = Place(static _ => { }, default, default);
        ghostBlock.SetDiagonalWall();

        ghostBlock.Move(Click, forceSurface: true);
        Assert.IsTrue(ghostBlock.MoveHalf(Click, floor: true, SurfaceHalf.Main));

        AssertHalf(ghostBlock.Floor, SurfaceHalf.Step, 2, 2, 2);
        AssertHalf(ghostBlock.Floor, SurfaceHalf.Main, 0, 0, 0);
        Assert.AreEqual("floor: wall / (2, 2, 2)\nceiling: wall / (0, 0, 0)", ghostBlock.InfoMessage());
    }

    [TestMethod]
    public void TheCollisionHasTheHalvesOfTheGhostBlockOverTheDrawnSurface()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            GhostBlockInstance ghostBlock = Place(room => room.FloorCorners(1, 1, 4 * Click, 5 * Click, 6 * Click, 7 * Click), Step(split, main: 2, step: -1), default);
            SectorSurface drawn = ghostBlock.Sector.Floor;
            SectorSurface collision = ghostBlock.Sector.GetCollisionSurface(floor: true);

            Assert.AreEqual(split, collision.DiagonalSplit);

            foreach (SectorEdge corner in s_corners)
            {
                if (corner != split.GetApex())
                    Assert.AreEqual(drawn.GetHeight(corner) + 2 * Click, collision.GetHeight(corner, SurfaceHalf.Main), $"{split} {corner}");

                if (corner != split.GetMainCorner())
                    Assert.AreEqual(drawn.GetHeight(corner) - Click, collision.GetHeight(corner, SurfaceHalf.Step), $"{split} {corner}");
            }
        }
    }

    [TestMethod]
    public void AlongTheLineOfADrawnStepEachHalfMovesTheDrawnHalfOnItsSide()
    {
        foreach (DiagonalSplit drawn in s_splits)
        {
            foreach (DiagonalSplit own in new[] { drawn, drawn.GetOpposite() })
            {
                GhostBlockInstance ghostBlock = Place(static _ => { }, Step(own, main: 1, step: 3), default);
                ghostBlock.Sector.Floor = Step(drawn, main: 10, step: 5);

                SectorSurface collision = ghostBlock.Sector.GetCollisionSurface(floor: true);
                AssertHalf(collision, SurfaceHalf.Main, own == drawn ? 11 : 6);
                AssertHalf(collision, SurfaceHalf.Step, own == drawn ? 8 : 13);
                Assert.IsFalse(ghostBlock.ReplacesDrawnDiagonal(floor: true));
            }
        }
    }

    [TestMethod]
    public void TheOtherLineOfADrawnStepOrFoldIsReplaced_AndAFlatFloorOrASlopeHasNone()
    {
        SectorSurface own = Step(DiagonalSplit.XnZp, 1, 0);

        Assert.IsTrue(Place(static room => room.FloorCorners(1, 1, 0, 2 * Click, 0, 0, DiagonalSplit.XpZp), own, default).ReplacesDrawnDiagonal(floor: true));
        Assert.IsTrue(Place(static room => room.FloorCorners(1, 1, 0, 2 * Click, 0, 0), own, default).ReplacesDrawnDiagonal(floor: true), "A fold along the other line.");
        Assert.IsFalse(Place(static room => room.FloorCorners(1, 1, 2 * Click, 0, 0, 0), own, default).ReplacesDrawnDiagonal(floor: true), "A fold along the same line.");
        Assert.IsFalse(Place(static room => room.FloorCorners(1, 1, 0, 2 * Click, 2 * Click, 0), own, default).ReplacesDrawnDiagonal(floor: true), "A slope.");
        Assert.IsFalse(Place(static _ => { }, own, default).ReplacesDrawnDiagonal(floor: true));
    }

    [TestMethod]
    public void ADrawnWallWinsOverTheDiagonalOfTheGhostBlock()
    {
        GhostBlockInstance ghostBlock = Place(static room => room.DiagonalWall(1, 1, DiagonalSplit.XpZp), Step(DiagonalSplit.XpZp, main: 7, step: 2), default);

        Assert.IsFalse(ghostBlock.HasActingDiagonal(floor: true));
        SectorSurface acting = ghostBlock.GetActingOffsets(floor: true);
        Assert.AreEqual(new SectorSurface { XnZp = 2 * Click, XnZn = 2 * Click, XpZn = 2 * Click }, acting, "The offsets of the open half.");
        Assert.AreEqual(3, ghostBlock.GetHandles(floor: true).Count());

        // The offsets of the half on the open side move, those of the solid side stay.
        ghostBlock.Move(Click, forceSurface: true);
        AssertHalf(ghostBlock.Floor, SurfaceHalf.Step, 3);
        AssertHalf(ghostBlock.Floor, SurfaceHalf.Main, 7);

        ghostBlock.Sector.Type = SectorType.Wall;
        ghostBlock.Sector.Floor.DiagonalSplit = DiagonalSplit.None;
        ghostBlock.Sector.Ceiling.DiagonalSplit = DiagonalSplit.None;
        Assert.IsFalse(ghostBlock.Valid);
        Assert.AreEqual(ghostBlock.Sector.Floor, ghostBlock.Sector.GetCollisionSurface(floor: true));
    }

    [TestMethod]
    public void AWallHalfIsAWallOfTheCollisionOnly()
    {
        GhostBlockInstance ghostBlock = Place(static _ => { }, default, default);
        Assert.IsFalse(ghostBlock.Valid);

        ghostBlock.SetDiagonalWall();

        Assert.IsTrue(ghostBlock.Valid, "A wall has an effect without any offset.");
        Assert.IsTrue(ghostBlock.Sector.HasCollisionWall);
        Assert.IsFalse(ghostBlock.Sector.IsAnyWall);
    }

    [TestMethod]
    public void TheDiagonalTurnsWithTheRoom()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (var turn in new[] { new RectTransformation { QuadrantRotation = 1 }, new RectTransformation { MirrorX = true }, new RectTransformation { MirrorX = true, QuadrantRotation = 3 } })
            {
                SectorSurface own = Step(split, main: 4, step: 1);
                own.SetStepDiagonal(2 * Click, 3 * Click);
                GhostBlockInstance ghostBlock = Place(static room => room.FloorCorners(1, 1, 4 * Click, 5 * Click, 6 * Click, 7 * Click), own, default);

                // The collision of the turned sector is the turned collision.
                SectorSurface expected = ghostBlock.Sector.GetCollisionSurface(floor: true);
                expected.Transform(turn);
                expected.SplitDirectionToggled = false;
                ghostBlock.Sector.Transform(turn);

                Assert.AreEqual(expected, ghostBlock.Sector.GetCollisionSurface(floor: true), $"{split}, {turn.QuadrantRotation}, {turn.MirrorX}");
            }
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TurningAndMirroringARoomOfTheLevelTurnsTheWholeGhostBlock(bool wallHalf)
    {
        for (int turn = 0; turn < 8; turn++)
        {
            var transformation = new RectTransformation { MirrorX = turn >= 4, QuadrantRotation = turn % 4 };

            foreach (DiagonalSplit split in s_splits)
            {
                // Each corner of each half has an offset of its own, so that no two shapes agree.
                SectorSurface floor = Uneven(split, 1);
                SectorSurface ceiling = wallHalf ? Uneven(split, -20) : Uneven(split.GetOpposite(), -20);
                var builder = new LevelBuilder(TRVersion.Game.TombEngine);
                RoomBuilder roomBuilder = builder.AddRoom("Hall", 5, 4).FloorCorners(1, 2, 4 * Click, 5 * Click, 6 * Click, 8 * Click);
                GhostBlockInstance ghostBlock = roomBuilder.GhostBlock(1, 2, default, default);
                ghostBlock.SetShape(floor, ceiling, wallHalf);
                Level level = builder.Build();
                Room room = roomBuilder.Room;
                SectorSurface collision = ghostBlock.Sector.GetCollisionSurface(floor: true);

                Room turned = level.TransformRooms([room], transformation)[0];

                string name = $"{split}, {transformation.QuadrantRotation} quarters, mirror {transformation.MirrorX}";
                Assert.AreSame(ghostBlock, turned.GhostBlocks.Single(), name);
                Assert.AreEqual(transformation.Transform(new VectorInt2(1, 2), room.SectorSize), ghostBlock.SectorPosition, name);
                Assert.AreEqual(wallHalf, ghostBlock.HasWallHalf, name);
                AssertTurned(floor, ghostBlock.Floor, transformation, name);
                AssertTurned(ceiling, ghostBlock.Ceiling, transformation, name);
                AssertTurned(collision, ghostBlock.Sector.GetCollisionSurface(floor: true), transformation, name);
            }
        }

        static SectorSurface Uneven(DiagonalSplit split, int first)
        {
            var surface = new SectorSurface { DiagonalSplit = split };

            for (int i = 0; i < s_corners.Length; i++)
                surface.SetHeight(s_corners[i], (first + i) * Click);

            surface.SetStepDiagonal((first + 5) * Click, (first + 7) * Click);
            return surface;
        }

        // Compares the corners by where they are in the sector, which does not depend on the code that turns a surface.
        static void AssertTurned(SectorSurface before, SectorSurface after, RectTransformation transformation, string name)
        {
            foreach (SectorEdge corner in s_corners)
            {
                SectorEdge turned = Turned(corner, transformation);

                Assert.AreEqual(before.DiagonalSplit.GetMainCorner() == corner, after.DiagonalSplit.GetMainCorner() == turned, $"{name}: the main half at {corner}");

                foreach (SurfaceHalf half in new[] { SurfaceHalf.Main, SurfaceHalf.Step })
                {
                    if (corner != before.DiagonalSplit.GetOwnCorner(half == SurfaceHalf.Main ? SurfaceHalf.Step : SurfaceHalf.Main))
                        Assert.AreEqual(before.GetHeight(corner, half), after.GetHeight(turned, half), $"{name}: {corner} of the half {half}");
                }
            }
        }

        static SectorEdge Turned(SectorEdge corner, RectTransformation transformation)
        {
            var place = new VectorInt2(corner is SectorEdge.XpZp or SectorEdge.XpZn ? 1 : 0, corner is SectorEdge.XnZp or SectorEdge.XpZp ? 1 : 0);
            VectorInt2 turned = transformation.Transform(place, new VectorInt2(2, 2));

            return (turned.X, turned.Y) switch
            {
                (0, 1) => SectorEdge.XnZp,
                (1, 1) => SectorEdge.XpZp,
                (1, 0) => SectorEdge.XpZn,
                _ => SectorEdge.XnZn
            };
        }
    }

    [TestMethod]
    public void AWallHalfDoesNotTurnWithOnlyTheFloor()
    {
        GhostBlockInstance ghostBlock = Place(static _ => { }, default, default);
        ghostBlock.SetDiagonalWall();

        ghostBlock.Sector.Transform(new RectTransformation { QuadrantRotation = 1 }, onlyFloor: true);

        Assert.IsTrue(ghostBlock.HasWallHalf);
        Assert.AreEqual(DiagonalSplit.XnZp, ghostBlock.Floor.DiagonalSplit);
    }

    [TestMethod]
    public void AWallHalfNeedsTheSameDiagonalInTheFloorAndTheCeiling()
    {
        GhostBlockInstance ghostBlock = Place(static _ => { }, default, default);

        Assert.ThrowsException<ArgumentException>(() => ghostBlock.SetShape(default, default, wallHalf: true));
        Assert.ThrowsException<ArgumentException>(() => ghostBlock.SetShape(Step(DiagonalSplit.XnZp, 0, 0), Step(DiagonalSplit.XpZn, 0, 0), wallHalf: true));
    }

    [TestMethod]
    public void ACopyHasTheDiagonal()
    {
        GhostBlockInstance ghostBlock = Place(static _ => { }, default, default);
        ghostBlock.SetDiagonalWall();

        var copy = (GhostBlockInstance)ghostBlock.Clone();

        Assert.IsTrue(copy.HasShape(ghostBlock.Floor, ghostBlock.Ceiling, wallHalf: true));
    }

    private static SectorSurface Step(DiagonalSplit split, int main, int step)
    {
        var surface = new SectorSurface { DiagonalSplit = split };

        foreach (SectorEdge corner in s_corners)
            surface.SetHeight(corner, (corner == split.GetApex() ? step : main) * Click);

        return surface;
    }

    private static void AssertHalf(SectorSurface surface, SurfaceHalf half, int clicks)
        => AssertHalf(surface, half, clicks, clicks, clicks);

    // The heights at the corner that only the half has and at the two ends of the diagonal, in clicks.
    private static void AssertHalf(SectorSurface surface, SurfaceHalf half, int own, int atLowXEnd, int atHighXEnd)
    {
        (SectorEdge lowXEnd, SectorEdge highXEnd) = surface.DiagonalSplit.GetDiagonalCorners();

        Assert.AreEqual((own * Click, atLowXEnd * Click, atHighXEnd * Click),
            (surface.GetHeight(surface.DiagonalSplit.GetOwnCorner(half), half), surface.GetHeight(lowXEnd, half), surface.GetHeight(highXEnd, half)), $"{surface.DiagonalSplit}, {half}");
    }

    private static GhostBlockInstance Place(Action<RoomBuilder> shape, SectorSurface floor, SectorSurface ceiling)
    {
        RoomBuilder room = new LevelBuilder(TRVersion.Game.TombEngine).AddRoom("Room", 3, 3);
        shape(room);

        return room.GhostBlock(1, 1, floor, ceiling);
    }
}
