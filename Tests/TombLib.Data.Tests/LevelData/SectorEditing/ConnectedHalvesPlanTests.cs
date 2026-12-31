using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Data.Tests.LevelData.SectorEditing;

/// <summary>
/// A raise of the whole floor or ceiling of a selection moves the diagonal halves of its split sectors that meet the sectors around them, so a raised area
/// does not tear along its diagonal steps and diagonal walls: a connected step half follows, both halves connected keep their step, and a step half never
/// passes its main half. Each test raises a small room the way the editor does (the plan first, then every sector by the plan or by the raise of one
/// sector) and reads the heights back.
/// </summary>
[TestClass]
public class ConnectedHalvesPlanTests
{
    private const int Click = 256;

    // The selections of the tests lie inside a room of 7 by 7 sectors, whose border walls are row and column 0 and 6.
    private const int RoomSize = 7;

    [TestMethod]
    public void RaisingASunkenSquareMovesTheStepHalvesOfItsSplitCornersWithIt_AndLeavesTheirMainHalvesOnTheRoomFloor()
    {
        // A 3 by 3 pit two clicks deep whose corners are diagonal steps: the step half of each corner is the floor of the pit, its main half the floor around.
        Room room = CreateRoom();
        var pit = new RectangleInt2(2, 2, 4, 4);
        Flat(room, pit, -2 * Click);
        SplitCorner(room, 2, 2, DiagonalSplit.XnZn, main: 0, step: -2 * Click);
        SplitCorner(room, 4, 2, DiagonalSplit.XpZn, main: 0, step: -2 * Click);
        SplitCorner(room, 2, 4, DiagonalSplit.XnZp, main: 0, step: -2 * Click);
        SplitCorner(room, 4, 4, DiagonalSplit.XpZp, main: 0, step: -2 * Click);

        ConnectedHalvesPlan plan = Raise(room, pit, SectorVerticalPart.QA, Click);

        Assert.AreEqual(4, plan.Count, "Every corner is planned.");

        foreach (VectorInt2 corner in Corners(pit))
        {
            Assert.AreEqual(ConnectedHalfMove.StepHalf, plan.MoveOf(corner.X, corner.Y), $"The corner {corner}: only its step half meets the pit.");
            AssertHalves(room.Sectors[corner.X, corner.Y].Floor, main: 0, step: -Click, $"the corner {corner}");
        }

        AssertFlat(room, new RectangleInt2(3, 2, 3, 4), -Click, "the middle column of the pit");
        AssertFlat(room, new RectangleInt2(2, 3, 4, 3), -Click, "the middle row of the pit");
        AssertFlat(room, new RectangleInt2(1, 1, 5, 1), 0, "the floor around the pit");
    }

    [TestMethod]
    public void RaisingASquareWithFlatSplitCornersRaisesAllOfItEvenly()
    {
        // The step halves of the corners face into the square; a step half cannot rise above its main half, so each corner moves whole.
        Room room = CreateRoom();
        var square = new RectangleInt2(2, 2, 4, 4);
        SplitCorner(room, 2, 2, DiagonalSplit.XnZn, main: 0, step: 0);
        SplitCorner(room, 4, 2, DiagonalSplit.XpZn, main: 0, step: 0);
        SplitCorner(room, 2, 4, DiagonalSplit.XnZp, main: 0, step: 0);
        SplitCorner(room, 4, 4, DiagonalSplit.XpZp, main: 0, step: 0);

        ConnectedHalvesPlan plan = Raise(room, square, SectorVerticalPart.QA, Click);

        foreach (VectorInt2 corner in Corners(square))
        {
            Assert.AreEqual(ConnectedHalfMove.WholeSurface, plan.MoveOf(corner.X, corner.Y), $"The corner {corner}.");
            AssertHalves(room.Sectors[corner.X, corner.Y].Floor, main: Click, step: Click, $"the corner {corner}");
        }

        AssertFlat(room, square, Click, "the square");
    }

    [TestMethod]
    public void AStepHalfThatMatchesItsNeighbourFollowsTheRaise_AndOneThatDoesNotStays()
    {
        // A row of three sectors; the middle one is a step whose main half faces west and whose step half, two clicks lower, faces east.
        foreach ((int eastFloor, ConnectedHalfMove expected, int stepAfter) in new[]
        {
            (-2 * Click, ConnectedHalfMove.WholeSurface, -Click),
            (-Click, ConnectedHalfMove.PerSector, -2 * Click)
        })
        {
            Room room = CreateRoom();
            var row = new RectangleInt2(2, 3, 4, 3);
            SplitCorner(room, 3, 3, DiagonalSplit.XnZn, main: 0, step: -2 * Click);
            Flat(room, new RectangleInt2(4, 3, 4, 3), eastFloor);

            ConnectedHalvesPlan plan = Raise(room, row, SectorVerticalPart.QA, Click);

            string label = $"east floor at {eastFloor}";
            Assert.AreEqual(expected, plan.MoveOf(3, 3), label);
            AssertHalves(room.Sectors[3, 3].Floor, main: Click, step: stepAfter, label);
        }
    }

    [TestMethod]
    public void TheOpenHalfOfADiagonalWallFollowsTheFloorAroundIt_AndTheSolidHalfMovesWithIt()
    {
        Room room = CreateRoom();
        var row = new RectangleInt2(2, 3, 4, 3);
        Sector wall = room.Sectors[3, 3];
        wall.Type = SectorType.Wall;
        wall.Floor.DiagonalSplit = DiagonalSplit.XnZn;
        wall.Ceiling.DiagonalSplit = DiagonalSplit.XnZn;

        ConnectedHalvesPlan plan = Raise(room, row, SectorVerticalPart.QA, Click);

        Assert.AreEqual(ConnectedHalfMove.WholeSurface, plan.MoveOf(3, 3), "The open half meets the east floor; the solid half goes with it as a full wall does.");
        AssertHalves(wall.Floor, main: Click, step: Click, "the diagonal wall");
        AssertFlat(room, new RectangleInt2(4, 3, 4, 3), Click, "the floor the open half faces");
    }

    [TestMethod]
    [DataRow(SectorVerticalPart.QA, 1)]
    [DataRow(SectorVerticalPart.QA, -1)]
    [DataRow(SectorVerticalPart.WS, 1)]
    [DataRow(SectorVerticalPart.WS, -1)]
    public void ARoomWithDiagonalWallsInItsCorners_LooksAfterARaiseAsIfItHadBeenBuiltAtThatHeight(SectorVerticalPart surface, int direction)
    {
        const int Presses = 8;
        int change = direction * Click;

        Room raised = CreateRoomWithDiagonalWalls();
        var inside = new RectangleInt2(1, 1, RoomSize - 2, RoomSize - 2);

        for (int press = 0; press < Presses; press++)
            Raise(raised, inside, surface, change);

        Room built = CreateRoomWithDiagonalWalls();

        foreach (VectorInt2 position in new SectorRegion(inside).SectorsWidened())
        {
            Sector sector = built.Sectors[position.X, position.Y];

            if (surface == SectorVerticalPart.QA)
                sector.Floor.SetHeight(Presses * change);
            else
                sector.Ceiling.SetHeight(Room.DefaultHeight + Presses * change);
        }

        CollectionAssert.AreEqual(Triangles(built), Triangles(raised), "No step may be left at a diagonal wall.");
    }

    [TestMethod]
    public void ANeighbourOutsideTheSelectionDoesNotCount()
    {
        Room room = CreateRoom();
        SplitCorner(room, 3, 3, DiagonalSplit.XnZn, main: 0, step: 0);

        // The step half faces east and north; the selection ends at the sector, so the sectors there do not move.
        var row = new RectangleInt2(2, 3, 3, 3);
        ConnectedHalvesPlan plan = Raise(room, row, SectorVerticalPart.QA, Click);

        Assert.AreEqual(ConnectedHalfMove.PerSector, plan.MoveOf(3, 3));
        AssertHalves(room.Sectors[3, 3].Floor, main: Click, step: 0, "the step at the border of the selection");
    }

    [TestMethod]
    public void ASelectionOfOneSectorIsNotPlanned()
    {
        Room room = CreateRoom();
        SplitCorner(room, 3, 3, DiagonalSplit.XnZn, main: 0, step: 0);

        ConnectedHalvesPlan plan = Raise(room, new RectangleInt2(3, 3, 3, 3), SectorVerticalPart.QA, Click);

        Assert.AreEqual(0, plan.Count);
        AssertHalves(room.Sectors[3, 3].Floor, main: Click, step: 0, "the single sector, raised by its main half as before");
    }

    [TestMethod]
    public void CeilingsFollowTheSameRule_AndAStepHalfNeverSinksBelowItsMainHalf()
    {
        // A row whose middle ceiling is a step: the main half meets the west ceiling one click lower than the room ceiling, the step half the room
        // ceiling to the east, one click higher than the main half. Lowering the row moves the step half alone until it would sink below its main half.
        const int ceiling = Room.DefaultHeight;
        Room room = CreateRoom();
        var row = new RectangleInt2(2, 3, 4, 3);
        FlatCeiling(room, new RectangleInt2(2, 3, 2, 3), ceiling - Click);
        Sector step = room.Sectors[3, 3];
        step.Ceiling.DiagonalSplit = DiagonalSplit.XnZn;
        step.Ceiling.SetHeight(ceiling - Click);
        step.Ceiling.XpZp = ceiling;

        ConnectedHalvesPlan first = Raise(room, new RectangleInt2(3, 3, 4, 3), SectorVerticalPart.WS, -Click);

        Assert.AreEqual(ConnectedHalfMove.StepHalf, first.MoveOf(3, 3), "Only the step half meets the selected east ceiling.");
        AssertHalves(step.Ceiling, main: ceiling - Click, step: ceiling - Click, "the step lowered to its main half");

        ConnectedHalvesPlan second = Raise(room, new RectangleInt2(3, 3, 4, 3), SectorVerticalPart.WS, -Click);

        Assert.AreEqual(ConnectedHalfMove.WholeSurface, second.MoveOf(3, 3), "The step half would sink below its main half.");
        AssertHalves(step.Ceiling, main: ceiling - 2 * Click, step: ceiling - 2 * Click, "the step lowered whole");

        // With the west ceiling level with the main half again, both halves meet a selected ceiling at the same heights.
        FlatCeiling(room, new RectangleInt2(2, 3, 2, 3), ceiling - 2 * Click);
        ConnectedHalvesPlan both = Raise(room, row, SectorVerticalPart.WS, Click);

        Assert.AreEqual(ConnectedHalfMove.WholeSurface, both.MoveOf(3, 3));
        AssertHalves(step.Ceiling, main: ceiling - Click, step: ceiling - Click, "the step raised whole with the row");
    }

    [TestMethod]
    public void AStepHalfMovesAloneUntilItReachesItsMainHalf_ThenTheWholeSectorMoves()
    {
        Room room = CreateRoom();
        var row = new RectangleInt2(3, 3, 4, 3);
        SplitCorner(room, 3, 3, DiagonalSplit.XnZn, main: 0, step: -Click);
        Flat(room, new RectangleInt2(4, 3, 4, 3), -Click);

        Assert.AreEqual(ConnectedHalfMove.StepHalf, Raise(room, row, SectorVerticalPart.QA, Click).MoveOf(3, 3));
        AssertHalves(room.Sectors[3, 3].Floor, main: 0, step: 0, "the step half level with its main half");

        Assert.AreEqual(ConnectedHalfMove.WholeSurface, Raise(room, row, SectorVerticalPart.QA, Click).MoveOf(3, 3));
        AssertHalves(room.Sectors[3, 3].Floor, main: Click, step: Click, "the sector raised whole");

        // A raise of more than the step would also pass the main half.
        SplitCorner(room, 3, 3, DiagonalSplit.XnZn, main: 0, step: -Click);
        Flat(room, new RectangleInt2(4, 3, 4, 3), -Click);

        Assert.AreEqual(ConnectedHalfMove.WholeSurface, Raise(room, row, SectorVerticalPart.QA, 2 * Click).MoveOf(3, 3));
        AssertHalves(room.Sectors[3, 3].Floor, main: 2 * Click, step: Click, "the sector raised whole by two clicks");
    }

    [TestMethod]
    public void AHeldHalfIsMovedAsThatHalf_AndANeighbourHeldAsAHalfCountsOnlyAcrossThatHalf()
    {
        Room room = CreateRoom();
        SplitCorner(room, 3, 3, DiagonalSplit.XnZn, main: 0, step: -Click);
        SplitCorner(room, 4, 3, DiagonalSplit.XpZn, main: 0, step: -Click);

        // The steps face each other along their step halves (at the apex of each, one click down).
        SectorRegion both = new SectorRegion(new RectangleInt2(3, 3, 4, 3));
        Assert.AreEqual(ConnectedHalfMove.StepHalf, ConnectedHalvesPlan.Create(room, both, SectorVerticalPart.QA, Click).MoveOf(3, 3), "Held whole, the east step's step half moves.");

        SectorRegion eastMainHalf = both.WithPart(new VectorInt2(4, 3), SectorPart.Half(SectorEdge.XpZn, SectorVerticalPart.QA));
        ConnectedHalvesPlan plan = ConnectedHalvesPlan.Create(room, eastMainHalf, SectorVerticalPart.QA, Click);

        Assert.AreEqual(ConnectedHalfMove.PerSector, plan.MoveOf(3, 3), "The east step moves only its main half, which does not meet the west step.");
        Assert.AreEqual(ConnectedHalfMove.PerSector, plan.MoveOf(4, 3), "A held half is already what the raise moves.");
        Assert.AreEqual(0, plan.Count);

        SectorRegion eastStepHalf = both.WithPart(new VectorInt2(4, 3), SectorPart.Half(SectorEdge.XnZp, SectorVerticalPart.QA));
        Assert.AreEqual(ConnectedHalfMove.StepHalf, ConnectedHalvesPlan.Create(room, eastStepHalf, SectorVerticalPart.QA, Click).MoveOf(3, 3), "The east step half moves, and the west one with it.");
    }

    [TestMethod]
    public void ADetachedStepHalfConnectsByItsOwnHeights_AndMovesWithThem()
    {
        // The step half slopes along the diagonal: its edges read its own heights, and the neighbour to the east matches them.
        Room room = CreateRoom();
        var row = new RectangleInt2(3, 3, 4, 3);
        Sector sector = room.Sectors[3, 3];
        sector.Floor.DiagonalSplit = DiagonalSplit.XnZn;
        sector.Floor.SetHeight(Click);
        sector.Floor.XpZp = -Click;
        sector.Floor.SetStepDiagonal(-Click, -2 * Click);

        // The east edge of the step half runs from the apex (XpZp, -1 click) to its own height at XpZn (the higher X end, -2 clicks).
        Sector east = room.Sectors[4, 3];
        east.Floor.XnZp = -Click;
        east.Floor.XnZn = -2 * Click;
        east.Floor.XpZp = -Click;
        east.Floor.XpZn = -2 * Click;

        ConnectedHalvesPlan plan = Raise(room, row, SectorVerticalPart.QA, Click);

        Assert.AreEqual(ConnectedHalfMove.StepHalf, plan.MoveOf(3, 3));
        Assert.AreEqual(0, sector.Floor.XpZp, "The apex.");
        Assert.AreEqual((0, -Click), sector.Floor.GetStepDiagonal(), "The step half's own heights move with it.");
        Assert.AreEqual(Click, sector.Floor.XnZn, "The main half stays.");
    }

    [TestMethod]
    public void ApplyingLeavesASectorToTheRaiseOfOneSectorWhenTheMoveDoesNotFitIt()
    {
        var sector = new Sector(0, Room.DefaultHeight);

        Assert.IsFalse(ConnectedHalvesPlan.Apply(sector, SectorVerticalPart.QA, ConnectedHalfMove.PerSector, Click));
        Assert.IsFalse(ConnectedHalvesPlan.Apply(sector, SectorVerticalPart.QA, ConnectedHalfMove.StepHalf, Click), "A floor with no diagonal split has no step half.");
        Assert.AreEqual(0, sector.Floor.Max);

        Assert.IsTrue(ConnectedHalvesPlan.Apply(sector, SectorVerticalPart.QA, ConnectedHalfMove.WholeSurface, Click));
        Assert.AreEqual(Click, sector.Floor.Min);
    }

    // A room with a diagonal wall in each corner, the solid half in the corner, and a line of two diagonal walls that stand free in the middle.
    private static Room CreateRoomWithDiagonalWalls()
    {
        Room room = CreateRoom();
        const int Last = RoomSize - 2;

        foreach ((int x, int z, DiagonalSplit split) in new[]
        {
            (1, 1, DiagonalSplit.XnZn), (Last, 1, DiagonalSplit.XpZn), (1, Last, DiagonalSplit.XnZp), (Last, Last, DiagonalSplit.XpZp),
            (3, 3, DiagonalSplit.XnZn), (4, 3, DiagonalSplit.XpZn)
        })
        {
            Sector sector = room.Sectors[x, z];
            sector.Type = SectorType.Wall;
            sector.Floor.DiagonalSplit = split;
            sector.Ceiling.DiagonalSplit = split;
        }

        return room;
    }

    // The triangles that the room is drawn with, in an order of their own.
    private static List<string> Triangles(Room room)
    {
        room.BuildGeometry();

        IReadOnlyList<Vector3> points = room.Drawn.Positions;
        var triangles = new List<string>();

        for (int i = 0; i < points.Count; i += 3)
            triangles.Add($"{points[i]} {points[i + 1]} {points[i + 2]}");

        triangles.Sort(System.StringComparer.Ordinal);
        return triangles;
    }

    private static Room CreateRoom()
        => new(Level.CreateSimpleLevel(), RoomSize, RoomSize, Vector3.One);

    // Raises the selection the way the editor raises the whole face: the plan of the room as it is, then each sector by the plan, or by the step-wise raise of
    // one sector (its held half, or its main half), and the heights fixed.
    private static ConnectedHalvesPlan Raise(Room room, SectorRegion region, SectorVerticalPart surface, int increment)
    {
        ConnectedHalvesPlan plan = ConnectedHalvesPlan.Create(room, region, surface, increment);

        foreach (VectorInt2 position in region.SectorsWidened())
        {
            Sector sector = room.Sectors[position.X, position.Y];

            if (!ConnectedHalvesPlan.Apply(sector, surface, plan.MoveOf(position.X, position.Y), increment))
            {
                bool stepHalf = region.PartAt(position).HalfOn(sector, surface) == SurfaceHalf.Step;
                SectorHeights.RaiseStepWise(room, position.X, position.Y, surface, stepHalf, increment);
            }

            sector.FixHeights(surface);
        }

        return plan;
    }

    // Makes one sector a flat diagonal step: the main half at one height, the step half (the apex) at another.
    private static void SplitCorner(Room room, int x, int z, DiagonalSplit split, int main, int step)
    {
        Sector sector = room.Sectors[x, z];
        sector.Floor.JoinStepHalf();
        sector.Floor.DiagonalSplit = split;
        sector.Floor.SetHeight(main);
        sector.Floor.SetHeight(split.GetApex(), step);
    }

    private static void Flat(Room room, RectangleInt2 area, int height)
    {
        foreach (VectorInt2 position in new SectorRegion(area).SectorsWidened())
            room.Sectors[position.X, position.Y].Floor.SetHeight(height);
    }

    private static void FlatCeiling(Room room, RectangleInt2 area, int height)
    {
        foreach (VectorInt2 position in new SectorRegion(area).SectorsWidened())
            room.Sectors[position.X, position.Y].Ceiling.SetHeight(height);
    }

    private static IEnumerable<VectorInt2> Corners(RectangleInt2 area)
        => [new(area.X0, area.Y0), new(area.X1, area.Y0), new(area.X0, area.Y1), new(area.X1, area.Y1)];

    // The main half at its own corner and both diagonal corners, the step half at the apex and its two diagonal corners.
    private static void AssertHalves(SectorSurface surface, int main, int step, string label)
    {
        foreach (SectorEdge corner in new[] { surface.DiagonalSplit.GetMainCorner(), surface.DiagonalSplit.GetDiagonalCorners().AtLowXEnd, surface.DiagonalSplit.GetDiagonalCorners().AtHighXEnd })
            Assert.AreEqual(main, surface.GetHeight(corner, SurfaceHalf.Main), $"{label}: the main half at {corner}");

        foreach (SectorEdge corner in new[] { surface.DiagonalSplit.GetApex(), surface.DiagonalSplit.GetDiagonalCorners().AtLowXEnd, surface.DiagonalSplit.GetDiagonalCorners().AtHighXEnd })
            Assert.AreEqual(step, surface.GetHeight(corner, SurfaceHalf.Step), $"{label}: the step half at {corner}");
    }

    private static void AssertFlat(Room room, RectangleInt2 area, int height, string label)
    {
        foreach (VectorInt2 position in new SectorRegion(area).SectorsWidened())
        {
            SectorSurface floor = room.Sectors[position.X, position.Y].Floor;

            if (floor.DiagonalSplit != DiagonalSplit.None)
                continue;

            Assert.AreEqual(height, floor.Min, $"{label}: the lowest corner of {position}");
            Assert.AreEqual(height, floor.Max, $"{label}: the highest corner of {position}");
        }
    }
}
