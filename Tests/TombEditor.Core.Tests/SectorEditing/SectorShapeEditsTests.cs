using System.Numerics;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.Tests.SectorEditing;

/// <summary>
/// The shape edits of the Sectors and Geometry commands: where a new diagonal step or wall goes, that setting it again turns it, which split diagonals a flip turns, and that the border walls
/// of a room never change.
/// </summary>
[TestClass]
public sealed class SectorShapeEditsTests
{
    private const int X = 2;
    private const int Z = 2;

    // The corners in the order that the step is looked for in, with the split of a step at each of them.
    private static readonly (SectorEdge Corner, DiagonalSplit Split)[] s_corners =
    [
        (SectorEdge.XnZp, DiagonalSplit.XnZp),
        (SectorEdge.XpZp, DiagonalSplit.XpZp),
        (SectorEdge.XpZn, DiagonalSplit.XpZn),
        (SectorEdge.XnZn, DiagonalSplit.XnZn)
    ];

    [TestMethod]
    public void ANewFloorStepIsAtTheHighestCorner_TheCornersBesideItRiseToIt_AndTheOppositeCornerStays()
    {
        foreach ((SectorEdge corner, DiagonalSplit split) in s_corners)
        {
            Room room = CreateRoom();
            Sector sector = room.Sectors[X, Z];

            for (SectorEdge other = 0; other < SectorEdge.Count; other++)
                sector.Floor.SetHeight(other, other == corner ? 768 : 128 * (int)other);

            int opposite = sector.Floor.GetHeight(Opposite(corner));

            SectorShapeEdits.SetDiagonalSplit(room, Single, ceiling: false);

            Assert.AreEqual(split, sector.Floor.DiagonalSplit, corner.ToString());
            Assert.AreEqual(SectorType.Floor, sector.Type);

            foreach (SectorEdge beside in Beside(corner))
                Assert.AreEqual(768, sector.Floor.GetHeight(beside), $"{corner}: the corner {beside} beside the step.");

            Assert.AreEqual(opposite, sector.Floor.GetHeight(Opposite(corner)), $"{corner}: the opposite corner.");
        }
    }

    [TestMethod]
    public void ANewCeilingStepIsAtTheLowestCorner()
    {
        foreach ((SectorEdge corner, DiagonalSplit split) in s_corners)
        {
            Room room = CreateRoom();
            Sector sector = room.Sectors[X, Z];

            sector.Ceiling.SetHeight(corner, 2048);

            SectorShapeEdits.SetDiagonalSplit(room, Single, ceiling: true);

            Assert.AreEqual(split, sector.Ceiling.DiagonalSplit, corner.ToString());

            foreach (SectorEdge beside in Beside(corner))
                Assert.AreEqual(2048, sector.Ceiling.GetHeight(beside), $"{corner}: the corner {beside} beside the step.");
        }
    }

    [TestMethod]
    public void OfCornersOfTheSameHeightTheStepTakesTheFirst_NorthWestThenNorthEastThenSouthEast()
    {
        Room room = CreateRoom();
        Sector sector = room.Sectors[X, Z];

        sector.Floor.SetHeight(SectorEdge.XpZp, 512);
        sector.Floor.SetHeight(SectorEdge.XnZn, 512);

        SectorShapeEdits.SetDiagonalSplit(room, Single, ceiling: false);

        Assert.AreEqual(DiagonalSplit.XpZp, sector.Floor.DiagonalSplit);
    }

    [TestMethod]
    public void SettingAStepAgainTurnsItByAQuarter_SoFourTimesBringItBack()
    {
        Room room = CreateRoom();
        Sector sector = room.Sectors[X, Z];

        sector.Floor.SetHeight(SectorEdge.XnZp, 512);
        SectorShapeEdits.SetDiagonalSplit(room, Single, ceiling: false);

        DiagonalSplit first = sector.Floor.DiagonalSplit;
        var seen = new HashSet<DiagonalSplit> { first };

        for (int turn = 1; turn < 4; turn++)
        {
            SectorShapeEdits.SetDiagonalSplit(room, Single, ceiling: false);
            seen.Add(sector.Floor.DiagonalSplit);
        }

        Assert.AreEqual(4, seen.Count, "Each turn puts the step at another corner.");

        SectorShapeEdits.SetDiagonalSplit(room, Single, ceiling: false);

        Assert.AreEqual(first, sector.Floor.DiagonalSplit);
    }

    [TestMethod]
    public void ADiagonalWallFollowsTheStepOfItsFloor_OnTheCeilingToo()
    {
        Room room = CreateRoom();
        Sector sector = room.Sectors[X, Z];

        sector.Floor.SetHeight(SectorEdge.XpZn, 512);

        SectorShapeEdits.SetDiagonalWall(room, Single);

        Assert.AreEqual(SectorType.Wall, sector.Type);
        Assert.AreEqual(DiagonalSplit.XpZn, sector.Floor.DiagonalSplit);
        Assert.AreEqual(DiagonalSplit.XpZn, sector.Ceiling.DiagonalSplit);
    }

    [TestMethod]
    public void TheFloorOfANewDiagonalWallStaysUnderItsCeiling()
    {
        Room room = CreateRoom();
        Sector sector = room.Sectors[X, Z];

        // The split raises the floor beside the highest corner to eight clicks, above the ceiling there.
        sector.Floor = new SectorSurface { XnZp = 8 * 256 };
        sector.Ceiling = new SectorSurface { XnZp = 9 * 256, XpZp = 256, XpZn = 5 * 256, XnZn = 256 };

        SectorShapeEdits.SetDiagonalWall(room, Single);

        Assert.AreEqual(0, sector.Floor.GetHeight(SectorEdge.XpZn), "The open half keeps its floor.");

        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
            Assert.IsTrue(sector.Floor.GetHeight(corner) <= sector.Ceiling.GetHeight(corner), $"{corner}: the floor is not above the ceiling.");
    }

    [TestMethod]
    public void AFlipTurnsTheSplitOfASurfaceWithoutAStep_AndLeavesAStepAndTheOtherSurface()
    {
        Room room = CreateRoom();
        Sector plain = room.Sectors[X, Z];
        Sector stepped = room.Sectors[X + 1, Z];

        plain.Floor.SetHeight(SectorEdge.XnZp, 256);
        stepped.Floor.DiagonalSplit = DiagonalSplit.XnZp;

        SectorShapeEdits.FlipSplit(room, new RectangleInt2(X, Z, X + 1, Z), ceiling: false);

        Assert.IsTrue(plain.Floor.SplitDirectionToggled);
        Assert.IsFalse(stepped.Floor.SplitDirectionToggled, "A floor with a diagonal step keeps its split.");
        Assert.IsFalse(plain.Ceiling.SplitDirectionToggled, "The ceiling is not the flipped surface.");

        SectorShapeEdits.FlipSplit(room, Single, ceiling: true);

        Assert.IsTrue(plain.Ceiling.SplitDirectionToggled);
    }

    [TestMethod]
    public void TheEditsOfTheWholeRoomLeaveItsBorderWalls()
    {
        Room room = CreateRoom();
        RectangleInt2 all = room.LocalArea;

        SectorShapeEdits.SetWall(room, all);
        SectorShapeEdits.SetSurface(room, all, ceiling: false);
        SectorShapeEdits.SetDiagonalWall(room, all);

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                bool border = x == 0 || z == 0 || x == room.NumXSectors - 1 || z == room.NumZSectors - 1;

                if (border)
                    Assert.AreEqual(SectorType.BorderWall, room.Sectors[x, z].Type, $"({x}, {z})");
                else
                    Assert.AreEqual(SectorType.Wall, room.Sectors[x, z].Type, $"({x}, {z})");
            }
        }
    }

    [TestMethod]
    public void AFloorOrCeilingSurfaceLosesOnlyItsOwnStep()
    {
        Room room = CreateRoom();
        Sector sector = room.Sectors[X, Z];

        sector.Type = SectorType.Wall;
        sector.Floor.DiagonalSplit = DiagonalSplit.XnZp;
        sector.Ceiling.DiagonalSplit = DiagonalSplit.XnZp;

        SectorShapeEdits.SetSurface(room, Single, ceiling: true);

        Assert.AreEqual(SectorType.Floor, sector.Type);
        Assert.AreEqual(DiagonalSplit.XnZp, sector.Floor.DiagonalSplit);
        Assert.AreEqual(DiagonalSplit.None, sector.Ceiling.DiagonalSplit);
    }

    [TestMethod]
    [DataRow(SectorType.Wall, false, false, false)]
    [DataRow(SectorType.Wall, true, false, false)]
    [DataRow(SectorType.Floor, false, false, true)]
    [DataRow(SectorType.Floor, true, true, false)]
    public void AWholeDiagonalWallGoesFromBothSurfaces_AndADiagonalStepOnlyFromOne(SectorType type, bool ceiling, bool floorStays, bool ceilingStays)
    {
        Room room = CreateRoom();
        Sector sector = room.Sectors[X, Z];

        sector.Type = type;
        sector.Floor.DiagonalSplit = DiagonalSplit.XnZp;
        sector.Ceiling.DiagonalSplit = DiagonalSplit.XnZp;
        sector.Ceiling.SetHeight(SectorEdge.XnZp, sector.Ceiling.XpZn - 256);

        SectorShapeEdits.SetSurface(room, Single, ceiling, wholeWalls: true);

        Assert.AreEqual(SectorType.Floor, sector.Type);
        Assert.AreEqual(floorStays, sector.Floor.DiagonalSplit != DiagonalSplit.None);
        Assert.AreEqual(ceilingStays, sector.Ceiling.DiagonalSplit != DiagonalSplit.None);
    }

    private static SectorRegion Single
        => new RectangleInt2(X, Z, X, Z);

    private static Room CreateRoom()
        => new(Level.CreateSimpleLevel(), 5, 5, Vector3.One);

    private static SectorEdge Opposite(SectorEdge corner)
        => (SectorEdge)(((int)corner + 2) % 4);

    private static SectorEdge[] Beside(SectorEdge corner)
        => [(SectorEdge)(((int)corner + 1) % 4), (SectorEdge)(((int)corner + 3) % 4)];
}
