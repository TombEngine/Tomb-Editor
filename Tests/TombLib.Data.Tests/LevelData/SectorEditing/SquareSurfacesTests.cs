using TombLib.LevelData;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;

namespace TombLib.Data.Tests.LevelData.SectorEditing;

/// <summary>Which floors and ceilings count as square, and which of them an edit made into triangles.</summary>
[TestClass]
public class SquareSurfacesTests
{
    [TestMethod]
    public void APlaneIsSquare_AndABentSurfaceIsNot()
    {
        Assert.IsTrue(IsSquareFloor(0, 0, 0, 0));
        Assert.IsTrue(IsSquareFloor(256, 256, 0, 0), "A slope of the whole sector.");
        Assert.IsTrue(IsSquareFloor(256, 512, 256, 0), "A slope toward a corner.");
        Assert.IsFalse(IsSquareFloor(256, 0, 0, 0));
        Assert.IsFalse(IsSquareFloor(256, 0, 256, 0));
    }

    [TestMethod]
    public void ASplitCountsOnlyWhereTheTwoHalvesAreNotOnePlane()
    {
        foreach (DiagonalSplit split in new[] { DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn })
        {
            Assert.IsTrue(IsSquareFloor(0, 0, 0, 0, split), split + ": a flat floor that is split for its textures.");
            Assert.IsFalse(IsSquareFloor(256, 256, 0, 0, split), split + ": the step half is flat, so it is a step on a slope.");

            var sector = new Sector(0, 1024);
            sector.Floor.XnZp = sector.Floor.XpZp = 256;
            Assert.IsTrue(DiagonalHalves.Detach(sector, SectorVerticalPart.QA, null));
            Assert.IsTrue(SquareSurfaces.IsSquare(sector, isCeiling: false), "Detached halves that still lie in the slope.");

            sector.Floor.SetStepDiagonal(1024, 1024);
            Assert.IsFalse(SquareSurfaces.IsSquare(sector, isCeiling: false));
        }
    }

    [TestMethod]
    public void AWallIsSquare_AndADiagonalWallIsNot()
    {
        var sector = new Sector(0, 1024) { Type = SectorType.Wall };
        sector.Floor.XnZp = 256;

        Assert.IsTrue(SquareSurfaces.IsSquare(sector, isCeiling: false), "Nobody sees the floor of a wall.");

        sector.Floor = new Sector(0, 1024).Floor;
        sector.Floor.DiagonalSplit = sector.Ceiling.DiagonalSplit = DiagonalSplit.XnZp;

        Assert.IsFalse(SquareSurfaces.IsSquare(sector, isCeiling: false));
        Assert.IsFalse(SquareSurfaces.IsSquare(sector, isCeiling: true));
    }

    [TestMethod]
    public void AGhostBlockCountsWithTheSurfaceOfTheCollision()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        Room room = level.Rooms[0]!;
        var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(3, 3) };
        Sector sector = room.Sectors[3, 3];

        room.AddObject(level, ghostBlock);
        ghostBlock.Floor.XnZp = ghostBlock.Floor.XpZp = 256;
        Assert.IsTrue(SquareSurfaces.IsSquare(sector, isCeiling: false), "A slope.");

        ghostBlock.Floor.XpZp = 0;
        Assert.IsFalse(SquareSurfaces.IsSquare(sector, isCeiling: false), "One corner.");
        Assert.IsTrue(SquareSurfaces.IsSquare(sector, isCeiling: true), "The ceiling is as it was.");

        ghostBlock.Floor.XnZp = 0;
        ghostBlock.SetDiagonalWall();
        Assert.IsFalse(SquareSurfaces.IsSquare(sector, isCeiling: false), "A wall in one half.");
        Assert.IsFalse(SquareSurfaces.IsSquare(sector, isCeiling: true));
    }

    [TestMethod]
    public void OnlyWhatWasSquareBeforeIsNew()
    {
        Room room = Level.CreateSimpleLevel(TRVersion.Game.TR4).Rooms[0]!;

        room.Sectors[3, 3].Floor.XnZp = 256;

        var before = new SquareSurfaces([room]);

        room.Sectors[3, 3].Floor.XnZp = 1024;
        room.Sectors[4, 5].Ceiling.XpZp -= 256;

        CollectionAssert.AreEqual(new[] { new SurfacePlace(room, 4, 5, IsCeiling: true) }, before.FindNewTriangles().ToArray());
        CollectionAssert.AreEqual(new[] { new SurfacePlace(room, 3, 3, IsCeiling: false), new SurfacePlace(room, 4, 5, IsCeiling: true) },
            new SquareSurfaces([]).FindNewTriangles(room).ToArray(), "Everything in a new room is new.");
    }

    [TestMethod]
    public void TheSectorsOfARoomThatGrewAreFoundAgain()
    {
        Room room = Level.CreateSimpleLevel(TRVersion.Game.TR4).Rooms[0]!;

        room.Sectors[3, 3].Floor.XnZp = 256;

        var before = new SquareSurfaces([room]);

        // As if the room had grown by one sector on its west side.
        room.Sectors[4, 3].Floor.XnZp = 256;
        room.Sectors[3, 3].Floor.XnZp = 0;

        Assert.AreEqual(0, before.FindNewTriangles(room, new VectorInt2(1, 0)).Count());
        Assert.AreEqual(1, before.FindNewTriangles(room).Count());
    }

    private static bool IsSquareFloor(int xnZp, int xpZp, int xpZn, int xnZn, DiagonalSplit split = DiagonalSplit.None)
    {
        var sector = new Sector(0, 1024);

        (sector.Floor.XnZp, sector.Floor.XpZp, sector.Floor.XpZn, sector.Floor.XnZn) = (xnZp, xpZp, xpZn, xnZn);
        sector.Floor.DiagonalSplit = split;

        return SquareSurfaces.IsSquare(sector, isCeiling: false);
    }
}
