using System.Numerics;
using TestSupport;
using TombEditor.Commands.Texturing;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombEditor.Texturing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.Texturing;

/// <summary>
/// With the texture coordinate fixer, a triangle of a floor or a ceiling shows the part of the texture that a whole square would show there. The diagonal that the triangle is really cut along
/// decides that: a diagonal step or wall and a triangular portal have their own, whatever the heights and the turned diagonal of the sector say.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TriangleTexturingTests
{
    private const int Click = Level.FullClickHeight;
    private const int LowerHeight = 8 * Click;

    private static readonly VectorInt2 s_square = new(2, 2);
    private static readonly VectorInt2 s_triangles = new(4, 4);
    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

    [TestMethod]
    [DataRow(true, false)]
    [DataRow(true, true)]
    [DataRow(false, false)]
    [DataRow(false, true)]
    public void TheHalvesOfADiagonalStep_ShowTheTextureAsASquareDoes(bool isFloor, bool isDiagonalTurned)
        => StaUiThread.Run(() =>
        {
            foreach (DiagonalSplit split in s_splits)
            {
                var builder = new LevelBuilder(TRVersion.Game.TombEngine);
                RoomBuilder hall = builder.AddRoom("Hall", 8, 8);
                (int x, int z) = (s_triangles.X, s_triangles.Y);

                if (isFloor)
                    hall.FloorCorners(x, z, Click, Click, Click, Click, split, isDiagonalTurned);
                else
                    hall.CeilingCorners(x, z, 10 * Click, 10 * Click, 10 * Click, 10 * Click, split, isDiagonalTurned);

                AssertTriangles(builder.Build(), hall.Room, isFloor, expectedTriangles: 2, split.ToString());
            }
        });

    [TestMethod]
    [DataRow(true, false)]
    [DataRow(true, true)]
    [DataRow(false, false)]
    [DataRow(false, true)]
    public void TheHalfBesideATriangularPortal_ShowsTheTextureAsASquareDoes(bool isFloor, bool isDiagonalTurned)
        => StaUiThread.Run(() =>
        {
            foreach (DiagonalSplit split in s_splits)
            {
                var builder = new LevelBuilder(TRVersion.Game.TombEngine);
                RoomBuilder lower = builder.AddRoom("Lower", 8, 8, ceiling: LowerHeight);
                RoomBuilder upper = builder.AddRoom("Upper", 8, 8, new VectorInt3(0, LowerHeight, 0));
                (int x, int z) = (s_triangles.X, s_triangles.Y);

                // The diagonal wall in the other room leaves half of the sector open.
                (isFloor ? lower : upper).DiagonalWall(x, z, split);
                lower.Portal(new RectangleInt2(s_triangles, s_triangles), PortalDirection.Ceiling, upper.Room);

                if (isFloor)
                    upper.FloorCorners(x, z, 0, 0, 0, 0, splitToggled: isDiagonalTurned);
                else
                    lower.CeilingCorners(x, z, LowerHeight, LowerHeight, LowerHeight, LowerHeight, splitToggled: isDiagonalTurned);

                AssertTriangles(builder.Build(), (isFloor ? upper : lower).Room, isFloor, expectedTriangles: 1, split.ToString());
            }
        });

    // Textures the flat square and the triangles alike, and compares the texture at each corner.
    private static void AssertTriangles(Level level, Room room, bool isFloor, int expectedTriangles, string name)
    {
        using var rig = SurfaceRig.Create();
        rig.Workspace.Open(level);

        SectorFace first = isFloor ? SectorFace.Floor : SectorFace.Ceiling;
        SectorFace second = isFloor ? SectorFace.Floor_Triangle2 : SectorFace.Ceiling_Triangle2;

        Dictionary<SectorEdge, Vector2> square = Texture(rig.Workspace, room, s_square, first);
        Assert.AreEqual(4, square.Values.Distinct().Count());

        int triangles = 0;

        foreach (SectorFace face in new[] { first, second })
        {
            Dictionary<SectorEdge, Vector2> triangle = Texture(rig.Workspace, room, s_triangles, face);

            if (triangle.Count == 0)
                continue;

            Assert.AreEqual(3, triangle.Count);
            triangles++;

            foreach ((SectorEdge corner, Vector2 coordinate) in triangle)
                Assert.AreEqual(square[corner], coordinate, $"{name}, {face}, {corner}");
        }

        Assert.AreEqual(expectedTriangles, triangles, name);
    }

    private static Dictionary<SectorEdge, Vector2> Texture(Workspace workspace, Room room, VectorInt2 position, SectorFace face)
    {
        if (room.GetFaceShape(position.X, position.Y, face) != FaceShape.Unknown)
            Assert.IsTrue(workspace.Get<FaceTexturing>().ApplyTextureToFace(room, position, face, FaceTextures.Tile, options: new FaceTexturingOptions(UvFixer: true, WarnAboutAttributes: false)));

        return FaceTextureCorners.Of(room, position, face);
    }
}
