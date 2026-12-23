using TombLib.LevelData.Compilers.Collision;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Tests.LevelData.Compilers.Collision;

/// <summary>
/// The plane of the step half that the compilers give the floor and ceiling portals of a diagonally split sector holds the three corners of the step half,
/// detached or not, for every split.
/// </summary>
[TestClass]
public class StepHalfShapeTests
{
    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

    [TestMethod]
    public void ThePlaneOfADetachedStepHalfHoldsItsThreeCorners()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            var surface = new SectorSurface { XnZp = 700, XpZp = 900, XpZn = 1100, XnZn = 1300, DiagonalSplit = split };
            surface.SetHeight(split.GetApex(), 256);
            surface.SetStepDiagonal(-512, 768);

            var plane = StepHalfShape.Plane(surface);

            foreach (var (corner, height) in surface.GetTriangle(SurfaceHalf.Step))
                Assert.AreEqual(height, HeightAt(plane, corner), $"{split} at {corner}");
        }
    }

    [TestMethod]
    public void ThePlaneOfAFlatStepHalfIsLevelAtItsApex()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            var surface = new SectorSurface { XnZp = 700, XpZp = 900, XpZn = 1100, XnZn = 1300, DiagonalSplit = split };

            Assert.AreEqual((surface.GetHeight(split.GetApex()), 0, 0), StepHalfShape.Plane(surface), $"{split}");
        }
    }

    private static int HeightAt((int HeightAtXnZn, int RiseAlongX, int RiseAlongZ) plane, SectorEdge corner) => corner switch
    {
        SectorEdge.XnZp => plane.HeightAtXnZn + plane.RiseAlongZ,
        SectorEdge.XpZp => plane.HeightAtXnZn + plane.RiseAlongX + plane.RiseAlongZ,
        SectorEdge.XpZn => plane.HeightAtXnZn + plane.RiseAlongX,
        _ => plane.HeightAtXnZn
    };
}
