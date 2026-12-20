using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Tests.LevelData.Analysis;

/// <summary>
/// The heights that <see cref="SurfaceShape"/> reads inside a sector agree with the triangles that the editor builds for the floors and ceilings, so the
/// spatial queries see the same surfaces as the user and the compiled level.
/// </summary>
[TestClass]
public class SurfaceShapeTests
{
    private static readonly SectorFace[] s_floorFaces = [SectorFace.Floor, SectorFace.Floor_Triangle2];
    private static readonly SectorFace[] s_ceilingFaces = [SectorFace.Ceiling, SectorFace.Ceiling_Triangle2];

    [TestMethod]
    public void EveryFloorAndCeilingTriangleOfTheGeometry_LiesOnTheSurfaceThatTheShapeReads()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Shapes", 10, 4);

        // Slopes on both diagonals, a twisted surface with its split toggled, diagonal steps at every corner and a diagonal wall.
        room.FloorCorners(1, 1, xnZp: 0, xpZp: 256, xpZn: 768, xnZn: 512)
            .FloorCorners(2, 1, xnZp: 512, xpZp: 0, xpZn: 256, xnZn: 1024, splitToggled: true)
            .FloorCorners(3, 1, xnZp: 1024, xpZp: 0, xpZn: 0, xnZn: 0, split: DiagonalSplit.XnZp)
            .FloorCorners(4, 1, xnZp: 0, xpZp: 768, xpZn: 256, xnZn: 0, split: DiagonalSplit.XpZp)
            .FloorCorners(5, 1, xnZp: 512, xpZp: 0, xpZn: 1024, xnZn: 0, split: DiagonalSplit.XpZn)
            .FloorCorners(6, 1, xnZp: 0, xpZp: 512, xpZn: 0, xnZn: 768, split: DiagonalSplit.XnZn)
            .CeilingCorners(1, 2, xnZp: 3072, xpZp: 2560, xpZn: 2816, xnZn: 3072)
            .CeilingCorners(2, 2, xnZp: 2048, xpZp: 3072, xpZn: 3072, xnZn: 3072, split: DiagonalSplit.XnZp)
            .DiagonalWall(7, 2, DiagonalSplit.XpZn);

        builder.Build();
        Room built = room.Room;
        int checkedTriangles = 0;

        foreach ((SectorFaceIdentity face, VertexRange range) in built.RoomGeometry.VertexRangeLookup)
        {
            bool floor = s_floorFaces.Contains(face.Face);

            if (!floor && !s_ceilingFaces.Contains(face.Face))
                continue;

            var cell = new RoomCell(built, face.Position.X, face.Position.Y);
            SurfaceShape shape = floor ? cell.Floor : cell.Ceiling;

            for (int index = 0; index < range.Count; index += 3)
            {
                Vector3 centroid = (built.RoomGeometry.VertexPositions[range.Start + index]
                    + built.RoomGeometry.VertexPositions[range.Start + index + 1]
                    + built.RoomGeometry.VertexPositions[range.Start + index + 2]) / 3.0f;

                float u = centroid.X / Level.SectorSizeUnit - face.Position.X;
                float v = centroid.Z / Level.SectorSizeUnit - face.Position.Y;

                Assert.AreEqual(centroid.Y, shape.HeightAt(u, v), 0.5f, $"{face.Face} of sector ({face.Position.X}, {face.Position.Y}) at ({u:0.00}, {v:0.00}).");
                checkedTriangles++;
            }
        }

        Assert.IsTrue(checkedTriangles > 40, "The room has its floor and ceiling triangles: " + checkedTriangles);
    }

    [TestMethod]
    public void TheWallHalfOfADiagonalWallIsSolid_AndTheOtherHalfIsOpenFloor()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Wall", 4, 4).DiagonalWall(1, 1, DiagonalSplit.XpZn);
        builder.Build();

        var cell = new RoomCell(room.Room, 1, 1);

        Assert.IsTrue(cell.IsSolidAt(0.9f, 0.1f), "The corner of the higher X and lower Z is the wall.");
        Assert.IsFalse(cell.IsSolidAt(0.1f, 0.9f), "The opposite corner is floor.");
    }

    [TestMethod]
    public void AGhostBlockRaisesTheFloorThatLaraCollidesWith()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Ghost", 4, 4);
        room.GhostBlock(1, 1, new SectorSurface { XnZp = 256, XpZp = 256, XpZn = 256, XnZn = 256 }, default);
        builder.Build();

        Assert.AreEqual(256.0f, new RoomCell(room.Room, 1, 1).FloorAt(0.5f, 0.5f));
        Assert.AreEqual(0.0f, new RoomCell(room.Room, 2, 1).FloorAt(0.5f, 0.5f));
    }
}
