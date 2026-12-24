using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// A floor or ceiling portal in a sector with a diagonal step whose halves cross: each half opens the triangle under it when all three of its corners meet the other side, and corners of both halves
/// together open nothing.
/// </summary>
[TestClass]
public class CrossingStepPortalTests
{
    private const int Click = Level.FullClickHeight;

    private static readonly Room s_room = new(new Level(), 3, 3, Vector3.Zero);
    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void EachHalfMeetsTheOtherSideForItself(bool ceiling)
    {
        int open = 0;

        foreach ((DiagonalSplit split, SectorSurface step) in GetCrossingSteps(ceiling))
        {
            foreach (SectorSurface other in new[] { Flat(0), Flat(1), step, HalfAsPlane(step, SurfaceHalf.Main), HalfAsPlane(step, SurfaceHalf.Step) })
            {
                Room.RoomConnectionType expected = Expect(split, step, other);
                open += expected == Room.RoomConnectionType.NoPortal ? 0 : 1;

                Assert.AreEqual(expected, Connect(step, other, ceiling, offset: null), $"{Describe(split, step)}, other side {Describe(other.DiagonalSplit, other)}");
            }
        }

        Assert.IsTrue(open > 0, "Some halves meet the other side.");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AGhostBlockThatMovesTheStepEvenlyOpensWhatTheMovedHalvesMeet(bool ceiling)
    {
        foreach ((DiagonalSplit split, SectorSurface step) in GetCrossingSteps(ceiling))
        {
            SectorSurface moved = step;
            moved.Offset(-Click);

            foreach (SectorSurface other in new[] { Flat(0), Flat(-1), moved, HalfAsPlane(moved, SurfaceHalf.Main) })
                Assert.AreEqual(Expect(split, moved, other), Connect(step, other, ceiling, offset: -Click), $"{Describe(split, moved)}, other side {Describe(other.DiagonalSplit, other)}");
        }
    }

    [TestMethod]
    public void BesideADiagonalWallOnlyTheHalfAtItsOpenHalfCounts()
    {
        foreach ((DiagonalSplit split, SectorSurface step) in GetCrossingSteps(ceiling: false))
        {
            Sector above = CreateSector();
            above.Floor = step;
            Sector below = CreateSector();
            below.Type = SectorType.Wall;
            below.Floor.DiagonalSplit = split;
            below.Ceiling.DiagonalSplit = split;

            Room.RoomConnectionType expected = IsHalfMet(split, step, default, SurfaceHalf.Step) ? Triangle(split.GetApex()) : Room.RoomConnectionType.NoPortal;

            Assert.AreEqual(expected, Room.CalculateRoomConnectionTypeWithoutAlternates(s_room, s_room, below, above), Describe(split, step));
        }
    }

    // Every step of the heights 0 and 1 click whose step half is past its main half at one end of the diagonal.
    private static IEnumerable<(DiagonalSplit Split, SectorSurface Surface)> GetCrossingSteps(bool ceiling)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            for (int heights = 0; heights < 64; heights++)
            {
                var surface = new SectorSurface { XnZp = Height(0), XpZp = Height(1), XpZn = Height(2), XnZn = Height(3), DiagonalSplit = split };
                surface.SetStepDiagonal(Height(4), Height(5));

                if (surface.HasReverseWall(!ceiling))
                    yield return (split, surface);

                int Height(int bit) => (heights >> bit & 1) * Click;
            }
        }
    }

    private static Room.RoomConnectionType Expect(DiagonalSplit split, SectorSurface step, SectorSurface other)
    {
        return (IsHalfMet(split, step, other, SurfaceHalf.Main), IsHalfMet(split, step, other, SurfaceHalf.Step)) switch
        {
            (true, true) => Room.RoomConnectionType.FullPortal,
            (true, false) => Triangle(split.GetMainCorner()),
            (false, true) => Triangle(split.GetApex()),
            _ => Room.RoomConnectionType.NoPortal
        };
    }

    private static bool IsHalfMet(DiagonalSplit split, SectorSurface step, SectorSurface other, SurfaceHalf half)
    {
        (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = split.GetDiagonalCorners();
        SectorEdge own = half == SurfaceHalf.Main ? split.GetMainCorner() : split.GetApex();

        return new[] { atLowXEnd, atHighXEnd, own }.All(corner => step.GetHeight(corner, half) == other.GetHeight(corner, half));
    }

    private static Room.RoomConnectionType Connect(SectorSurface step, SectorSurface other, bool ceiling, int? offset)
    {
        Sector sector = CreateSector();
        Sector otherSector = CreateSector();

        if (ceiling)
            (sector.Ceiling, otherSector.Floor) = (step, other);
        else
            (sector.Floor, otherSector.Ceiling) = (step, other);

        if (offset is { } height)
        {
            var offsets = new SectorSurface { XnZp = height, XpZp = height, XpZn = height, XnZn = height };
            var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(1, 1), Floor = ceiling ? default : offsets, Ceiling = ceiling ? offsets : default };
            Room room = new LevelBuilder(TRVersion.Game.TombEngine).AddRoom("Ghost block", 3, 3).Room;
            room.Sectors[1, 1] = sector;
            room.AddObject(room.Level, ghostBlock);
        }

        return ceiling
            ? Room.CalculateRoomConnectionTypeWithoutAlternates(s_room, s_room, sector, otherSector, includeGhostBlock: true)
            : Room.CalculateRoomConnectionTypeWithoutAlternates(s_room, s_room, otherSector, sector, includeGhostBlock: true);
    }

    private static SectorSurface Flat(int clicks)
    {
        var surface = new SectorSurface();
        surface.SetHeight(clicks * Click);

        return surface;
    }

    // The plane of a half over the whole sector.
    private static SectorSurface HalfAsPlane(SectorSurface step, SurfaceHalf half)
    {
        (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = step.DiagonalSplit.GetDiagonalCorners();
        SectorEdge own = half == SurfaceHalf.Main ? step.DiagonalSplit.GetMainCorner() : step.DiagonalSplit.GetApex();
        SectorEdge opposite = half == SurfaceHalf.Main ? step.DiagonalSplit.GetApex() : step.DiagonalSplit.GetMainCorner();

        var plane = new SectorSurface();
        plane.SetHeight(atLowXEnd, step.GetHeight(atLowXEnd, half));
        plane.SetHeight(atHighXEnd, step.GetHeight(atHighXEnd, half));
        plane.SetHeight(own, step.GetHeight(own, half));
        plane.SetHeight(opposite, step.GetHeight(atLowXEnd, half) + step.GetHeight(atHighXEnd, half) - step.GetHeight(own, half));

        return plane;
    }

    private static Sector CreateSector()
    {
        Sector sector = new LevelBuilder(TRVersion.Game.TombEngine).AddRoom("Room", 3, 3).Room.Sectors[1, 1];
        sector.Floor = default;
        sector.Ceiling = default;

        return sector;
    }

    private static Room.RoomConnectionType Triangle(SectorEdge own) => own switch
    {
        SectorEdge.XnZp => Room.RoomConnectionType.TriangularPortalXnZp,
        SectorEdge.XpZp => Room.RoomConnectionType.TriangularPortalXpZp,
        SectorEdge.XpZn => Room.RoomConnectionType.TriangularPortalXpZn,
        _ => Room.RoomConnectionType.TriangularPortalXnZn
    };

    private static string Describe(DiagonalSplit split, SectorSurface surface)
        => $"{split} {surface.XnZp} {surface.XpZp} {surface.XpZn} {surface.XnZn}{(split == DiagonalSplit.None ? string.Empty : $", step half {surface.GetStepDiagonal()}")}";
}
