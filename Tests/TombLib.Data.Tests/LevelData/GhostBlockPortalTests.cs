using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// A floor portal of the collision in a sector with a ghost block: it is open where the moved floor still lies in the plane of the portal. On a diagonal step or wall the
/// half in the plane of the portal is the drawn portal, and only offsets of that half can close it.
/// </summary>
[TestClass]
public class GhostBlockPortalTests
{
    private const int Click = Level.FullClickHeight;

    private static readonly Room s_room = new(new Level(), 3, 3, Vector3.Zero);
    private static readonly SectorEdge[] s_corners = [SectorEdge.XnZp, SectorEdge.XpZp, SectorEdge.XpZn, SectorEdge.XnZn];
    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AGhostBlockWithoutOffsetsLeavesAPortalAsItIsDrawn(bool wall)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            (Room.RoomConnectionType drawn, Room.RoomConnectionType collision) = Connect(split, wall, default);

            Assert.AreNotEqual(Room.RoomConnectionType.NoPortal, drawn, split.ToString());
            Assert.AreEqual(drawn, collision, split.ToString());
        }
    }

    [TestMethod]
    public void OnlyTheOffsetsOfTheOpenHalfOfAStepCloseItsPortal()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (SectorEdge corner in new[] { SectorEdge.XnZp, SectorEdge.XpZp, SectorEdge.XpZn, SectorEdge.XnZn })
            {
                var offsets = new SectorSurface();
                offsets.SetHeight(corner, Click);
                (Room.RoomConnectionType drawn, Room.RoomConnectionType collision) = Connect(split, wall: false, offsets);

                Assert.AreEqual(corner == split.GetMainCorner() ? drawn : Room.RoomConnectionType.NoPortal, collision, $"{split}, {corner}");
            }
        }
    }

    [TestMethod]
    public void AGhostBlockThatLevelsAStepOpensTheWholePortal()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            SectorSurface offsets = Step(split);
            offsets.XnZp *= -1;
            offsets.XpZp *= -1;
            offsets.XpZn *= -1;
            offsets.XnZn *= -1;

            Assert.AreEqual(Room.RoomConnectionType.FullPortal, Connect(split, wall: false, offsets).Collision, split.ToString());
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AStepOpensThePortalWhereAHalfOfItLiesInThePlane(bool ceiling)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            Sector step = StepSector(split, ceiling);
            Sector flat = StepSector(DiagonalSplit.None, !ceiling);
            GhostBlockInstance ghostBlock = AddGhostBlock(step);

            foreach (SectorSurface offsets in Offsets(-4, -3, -2, -1, 0, 1, 2, 3, 4))
            {
                SetOffsets(ghostBlock, ceiling, offsets);

                (Sector below, Sector above) = ceiling ? (step, flat) : (flat, step);
                string message = $"{split}, {offsets.XnZp} {offsets.XpZp} {offsets.XpZn} {offsets.XnZn}";

                Assert.AreEqual(ExpectedConnection(below, above), Connect(below, above), message);

                // The main half is out of the plane at its other corners, so its own corner alone never opens it.
                if (offsets.GetHeight(split.GetApex()) == 0 && offsets.GetHeight(split.GetDiagonalCorners().AtLowXEnd) == 0 && offsets.GetHeight(split.GetDiagonalCorners().AtHighXEnd) == 0)
                    Assert.AreEqual(Triangle(split.GetApex()), Connect(below, above), message);
            }
        }
    }

    [TestMethod]
    public void AGhostBlockOnTheOtherSideOpensThePortalWhereItMeetsAHalfOfTheStep()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            Sector above = StepSector(split, ceiling: false);
            Sector below = StepSector(DiagonalSplit.None, ceiling: true);
            GhostBlockInstance ghostBlock = AddGhostBlock(below);

            foreach (SectorSurface offsets in Offsets(-2, -1, 1, 2, 0))
            {
                // Without offsets the portal is the drawn one.
                if (Clicks(offsets).All(static offset => offset == 0))
                    continue;

                SetOffsets(ghostBlock, ceiling: true, offsets);

                Assert.AreEqual(ExpectedConnection(below, above), Connect(below, above), $"{split} {string.Join(' ', Clicks(offsets))}");
            }
        }
    }

    [TestMethod]
    public void GhostBlocksOnBothSidesOpenThePortalWhereAHalfOfEachMeets()
    {
        foreach (DiagonalSplit splitAbove in s_splits.Append(DiagonalSplit.None))
        {
            foreach (DiagonalSplit splitBelow in s_splits.Append(DiagonalSplit.None))
            {
                if (splitAbove == DiagonalSplit.None && splitBelow == DiagonalSplit.None)
                    continue;

                // Halves along different diagonals share no triangle.
                if (splitAbove != DiagonalSplit.None && splitBelow != DiagonalSplit.None && splitAbove != splitBelow && splitAbove != splitBelow.GetOpposite())
                    continue;

                Sector above = StepSector(splitAbove, ceiling: false);
                Sector below = StepSector(splitBelow, ceiling: true);
                GhostBlockInstance ghostAbove = AddGhostBlock(above);
                GhostBlockInstance ghostBelow = AddGhostBlock(below);

                foreach (SectorSurface offsetsAbove in Offsets(-2, 0, 2))
                {
                    foreach (SectorSurface offsetsBelow in Offsets(-2, 0, 2))
                    {
                        // Without offsets the portal is the drawn one.
                        if (Clicks(offsetsAbove).All(static offset => offset == 0) && Clicks(offsetsBelow).All(static offset => offset == 0))
                            continue;

                        SetOffsets(ghostAbove, ceiling: false, offsetsAbove);
                        SetOffsets(ghostBelow, ceiling: true, offsetsBelow);

                        Assert.AreEqual(ExpectedConnection(below, above), Connect(below, above),
                            $"{splitBelow} {string.Join(' ', Clicks(offsetsBelow))} | {splitAbove} {string.Join(' ', Clicks(offsetsAbove))}");
                    }
                }
            }
        }
    }

    [TestMethod]
    public void OffsetsOfTheOtherSurfaceLeaveThePortalAsItIsDrawn()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            // The four stored corners lie in the plane and the detached step half does not, so only the triangle of the main half is drawn open.
            Sector above = StepSector(split, ceiling: false);
            above.Floor.SetHeight(0);
            above.Floor.SetStepDiagonal(Click, Click);
            Sector below = StepSector(DiagonalSplit.None, ceiling: true);
            Room.RoomConnectionType drawn = Connect(below, above);

            GhostBlockInstance ghostBlock = AddGhostBlock(above);
            ghostBlock.Ceiling = new SectorSurface { XnZp = -Click, XpZp = -Click, XpZn = -Click, XnZn = -Click };

            Assert.AreEqual(drawn, Connect(below, above), split.ToString());
        }
    }

    [TestMethod]
    public void AGhostBlockThatBringsTheCeilingBelowToTheRaisedHalfOfAStepLeavesItClosed()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            Sector above = StepSector(split, ceiling: false);
            Sector below = StepSector(DiagonalSplit.None, ceiling: true);
            GhostBlockInstance ghostBlock = AddGhostBlock(below);

            foreach (int apex in new[] { 0, 2 })
            {
                SectorSurface offsets = Step(split);
                offsets.SetHeight(split.GetApex(), apex * Click);
                ghostBlock.Ceiling = offsets;

                Assert.AreEqual(Room.RoomConnectionType.NoPortal, Connect(below, above), $"{split} {apex}");
            }
        }
    }

    // The open part of a portal by its definition: each triangle where the three corners of a part above and of a part below meet, and the whole portal where the four stored corners do
    // and both sides are even or cut along the same diagonal. The four corners of a step count together only when a ghost block moves that step.
    private static Room.RoomConnectionType ExpectedConnection(Sector below, Sector above)
    {
        SectorSurface floor = above.GetCollisionSurface(floor: true);
        SectorSurface ceiling = below.GetCollisionSurface(floor: false);

        bool isFloorWhole = floor.DiagonalSplit == DiagonalSplit.None || above.GhostBlock?.ValidFloor == true;
        bool isCeilingWhole = ceiling.DiagonalSplit == DiagonalSplit.None || below.GhostBlock?.ValidCeiling == true;

        if (isFloorWhole && isCeilingWhole && s_corners.All(corner => floor.GetHeight(corner) == ceiling.GetHeight(corner)) && (IsEven(floor) || IsCutXEqualsZ(floor) == IsCutXEqualsZ(ceiling)))
            return Room.RoomConnectionType.FullPortal;

        SectorEdge[] open = [.. s_corners.Where(own => Triangles(floor, own, isFloorWhole, Math.Min).Any(triangleAbove => Triangles(ceiling, own, isCeilingWhole, Math.Max).Any(triangleBelow => triangleAbove.SequenceEqual(triangleBelow))))];

        return open.Length switch
        {
            0 => Room.RoomConnectionType.NoPortal,
            1 => Triangle(open[0]),
            _ => Room.RoomConnectionType.FullPortal
        };
    }

    // The heights of the triangle at a corner, once from the stored corners and once from the step half when the triangle is that half. A surface that is not even is cut along one diagonal, and
    // only the two triangles beside it are parts of it. Of a step that no ghost block moves, only the half nearest to the portal counts.
    private static IEnumerable<int[]> Triangles(SectorSurface surface, SectorEdge own, bool isWhole, Func<int, int, int> nearest)
    {
        DiagonalSplit along = s_splits.Single(split => split.GetMainCorner() == own);
        SectorEdge[] corners = [own, along.GetDiagonalCorners().AtLowXEnd, along.GetDiagonalCorners().AtHighXEnd];

        if (!isWhole)
        {
            SurfaceHalf half = surface.DiagonalSplit.GetMainCorner() == own ? SurfaceHalf.Main : SurfaceHalf.Step;

            if ((half == SurfaceHalf.Main || surface.DiagonalSplit.GetApex() == own)
                && corners[1..].All(corner => surface.GetHeight(corner, half) == nearest(surface.GetHeight(corner), surface.GetHeight(corner, SurfaceHalf.Step))))
                yield return [.. corners.Select(corner => surface.GetHeight(corner, half))];

            yield break;
        }

        if (IsEven(surface) || IsCutXEqualsZ(surface) == (own is SectorEdge.XnZp or SectorEdge.XpZn))
            yield return [.. corners.Select(corner => surface.GetHeight(corner))];

        if (surface.DiagonalSplit != DiagonalSplit.None && surface.DiagonalSplit.GetApex() == own)
            yield return [.. corners.Select(corner => surface.GetHeight(corner, SurfaceHalf.Step))];
    }

    // Whether the four stored corners lie in one plane.
    private static bool IsEven(SectorSurface surface)
        => SectorSurface.IsQuad2(surface.XnZp, surface.XpZp, surface.XpZn, surface.XnZn);

    private static bool IsCutXEqualsZ(SectorSurface surface)
        => surface.SplitDirectionIsXEqualsZWithDiagonalSplit;

    private static Room.RoomConnectionType Triangle(SectorEdge own) => own switch
    {
        SectorEdge.XnZp => Room.RoomConnectionType.TriangularPortalXnZp,
        SectorEdge.XpZp => Room.RoomConnectionType.TriangularPortalXpZp,
        SectorEdge.XpZn => Room.RoomConnectionType.TriangularPortalXpZn,
        _ => Room.RoomConnectionType.TriangularPortalXnZn
    };

    // The rooms are at the same height, so the plane of the portal is at height 0 of both.
    private static Room.RoomConnectionType Connect(Sector below, Sector above)
        => Room.CalculateRoomConnectionTypeWithoutAlternates(s_room, s_room, below, above, includeGhostBlock: true);

    // A sector whose main half is two clicks away from height 0, into its room, and whose step half lies at height 0; or a flat one at height 0.
    private static Sector StepSector(DiagonalSplit split, bool ceiling)
    {
        Sector sector = new LevelBuilder(TRVersion.Game.TombEngine).AddRoom("Step", 3, 3).Room.Sectors[1, 1];
        var surface = new SectorSurface();

        if (split != DiagonalSplit.None)
        {
            surface.SetHeight(ceiling ? -2 * Click : 2 * Click);
            surface.SetHeight(split.GetApex(), 0);
            surface.DiagonalSplit = split;
        }

        if (ceiling)
            sector.Ceiling = surface;
        else
            sector.Floor = surface;

        return sector;
    }

    private static GhostBlockInstance AddGhostBlock(Sector sector)
    {
        Level level = new LevelBuilder(TRVersion.Game.TombEngine).Level;
        Room room = new(level, 3, 3, Vector3.Zero);
        room.Sectors[1, 1] = sector;
        var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(1, 1) };
        room.AddObject(level, ghostBlock);

        return ghostBlock;
    }

    private static void SetOffsets(GhostBlockInstance ghostBlock, bool ceiling, SectorSurface offsets)
    {
        if (ceiling)
            ghostBlock.Ceiling = offsets;
        else
            ghostBlock.Floor = offsets;
    }

    // Every way to give the four corners one of the offsets.
    private static IEnumerable<SectorSurface> Offsets(params int[] clicks)
        => from xnZp in clicks
           from xpZp in clicks
           from xpZn in clicks
           from xnZn in clicks
           select new SectorSurface { XnZp = xnZp * Click, XpZp = xpZp * Click, XpZn = xpZn * Click, XnZn = xnZn * Click };

    private static int[] Clicks(SectorSurface offsets)
        => [offsets.XnZp / Click, offsets.XpZp / Click, offsets.XpZn / Click, offsets.XnZn / Click];

    // A step or a diagonal wall whose main half is two clicks above the plane of a floor portal and whose step half lies in it, with a ghost block.
    private static (Room.RoomConnectionType Drawn, Room.RoomConnectionType Collision) Connect(DiagonalSplit split, bool wall, SectorSurface offsets)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder upper = builder.AddRoom("Upper", 3, 3);
        RoomBuilder lower = builder.AddRoom("Lower", 3, 3, new VectorInt3(0, -12 * Click, 0));
        SectorSurface step = Step(split);

        upper.FloorCorners(1, 1, step.XnZp, step.XpZp, step.XpZn, step.XnZn, split);

        if (wall)
            upper.DiagonalWall(1, 1, split);

        upper.GhostBlock(1, 1, offsets, default);
        upper.Portal(new RectangleInt2(1, 1, 1, 1), PortalDirection.Floor, lower.Room);
        builder.Build();

        var position = new VectorInt2(1, 1);
        return (upper.Room.GetFloorRoomConnectionInfo(position).AnyType, upper.Room.GetFloorRoomConnectionInfo(position, includeGhostBlock: true).AnyType);
    }

    private static SectorSurface Step(DiagonalSplit split)
    {
        var step = new SectorSurface { XnZp = 2 * Click, XpZp = 2 * Click, XpZn = 2 * Click, XnZn = 2 * Click };
        step.SetHeight(split.GetApex(), 0);
        return step;
    }
}
