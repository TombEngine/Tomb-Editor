using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Tests.LevelData.Analysis;

/// <summary>The two triangles of the floor or the ceiling of a sector: which face and corner each has, what it is, and how the two differ.</summary>
[TestClass]
public class SurfaceTrianglesTests
{
    [TestMethod]
    public void AFlatFloorIsOneFace_WithNoDifference()
    {
        SurfaceTriangles triangles = Floor(static _ => { });

        Assert.IsTrue(triangles.IsOneFace);
        Assert.AreEqual(TriangleDifference.None, triangles.Difference);
        Assert.IsNull(triangles.Higher);
    }

    [TestMethod]
    [DataRow(DiagonalSplit.XnZp)]
    [DataRow(DiagonalSplit.XpZp)]
    [DataRow(DiagonalSplit.XpZn)]
    [DataRow(DiagonalSplit.XnZn)]
    public void EachTriangleOfAStepHasTheHeightsOfItsFace(DiagonalSplit split)
    {
        Room? drawn = null;
        SurfaceTriangles triangles = Floor(room => drawn = room.FloorCorners(2, 2, Height(SectorEdge.XnZp), Height(SectorEdge.XpZp), Height(SectorEdge.XpZn), Height(SectorEdge.XnZn), split).Room);

        Assert.AreEqual(TriangleDifference.Step, triangles.Difference);
        Assert.IsFalse(triangles.IsOneFace);

        foreach (SurfaceTriangle triangle in new[] { triangles.First, triangles.Second })
        {
            bool isApex = triangle.Corner == Apex();

            Assert.AreEqual((isApex ? 0 : 512, isApex ? 0 : 512), (triangle.Lowest, triangle.Highest), triangle.Corner.ToString());
            Assert.AreEqual(!isApex, triangles.Higher == triangle.Face);

            // The geometry of the room draws the face at the same height and through the corner of the triangle.
            VertexRange range = drawn!.RoomGeometry.VertexRangeLookup[new SectorFaceIdentity(2, 2, triangle.Face)];
            Vector3[] vertices = [.. Enumerable.Range(range.Start, range.Count).Select(index => drawn.RoomGeometry.VertexPositions[index])];

            Assert.IsTrue(vertices.All(vertex => vertex.Y == triangle.Lowest), triangle.Face.ToString());
            Assert.IsTrue(vertices.Any(vertex => (vertex.X, vertex.Z) == CornerPosition(triangle.Corner)), $"{triangle.Face} has the corner {triangle.Corner}.");
        }

        int Height(SectorEdge corner) => corner == Apex() ? 0 : 512;

        SectorEdge Apex() => split switch
        {
            DiagonalSplit.XnZp => SectorEdge.XpZn,
            DiagonalSplit.XpZp => SectorEdge.XnZn,
            DiagonalSplit.XpZn => SectorEdge.XnZp,
            _ => SectorEdge.XpZp
        };
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFlatTriangleBesideASlopeDiffers_AndEachFaceHasTheCornerThatTheRoomDraws(bool splitToggled)
    {
        Room? drawn = null;
        SurfaceTriangles triangles = Floor(room => drawn = room.FloorCorners(2, 2, 0, 0, 0, 256, splitToggled: splitToggled).Room);

        foreach (SurfaceTriangle triangle in new[] { triangles.First, triangles.Second })
        {
            VertexRange range = drawn!.RoomGeometry.VertexRangeLookup[new SectorFaceIdentity(2, 2, triangle.Face)];

            Assert.IsTrue(Enumerable.Range(range.Start, range.Count).Select(index => drawn.RoomGeometry.VertexPositions[index]).Any(vertex => (vertex.X, vertex.Z) == CornerPosition(triangle.Corner)),
                $"{triangle.Face} has the corner {triangle.Corner}.");
        }

        // Cut from XnZp to XpZn, one triangle holds the raised corner alone; cut the other way, both triangles rise to it.
        bool holdsItAlone = triangles.First.Corner is SectorEdge.XnZn or SectorEdge.XpZp;

        Assert.AreEqual(holdsItAlone ? TriangleDifference.Slope : TriangleDifference.None, triangles.Difference);
    }

    [TestMethod]
    public void ADiagonalWallHasAWallAndAnOpenTriangle_AndAFullWallHasNone()
    {
        SurfaceTriangles triangles = Floor(static room => room.DiagonalWall(2, 2, DiagonalSplit.XpZn));

        Assert.AreEqual(TriangleDifference.Wall, triangles.Difference);
        Assert.AreEqual(SectorEdge.XpZn, new[] { triangles.First, triangles.Second }.Single(static triangle => triangle.Kind == TriangleKind.Wall).Corner);

        Room room = PoolFixture.Build().Deck;
        Assert.IsNull(SurfaceTriangles.Of(room, 0, 2, floor: true));
    }

    [TestMethod]
    [DataRow(DiagonalSplit.None, true)]
    [DataRow(DiagonalSplit.XpZn, false)]
    public void TheEdgeOfAPoolIsHalfWaterHalfGround_AndOneFaceUntilItIsSplit(DiagonalSplit split, bool isOneFace)
    {
        (_, Room deck, _) = PoolFixture.Build(split);
        SurfaceTriangles edge = SurfaceTriangles.Of(deck, PoolFixture.Edge, PoolFixture.Edge, floor: true)!;
        SurfaceTriangle[] both = [edge.First, edge.Second];

        Assert.AreEqual((TriangleDifference.Portal, isOneFace), (edge.Difference, edge.IsOneFace));
        Assert.AreEqual(SectorEdge.XnZp, both.Single(static triangle => triangle.Kind == TriangleKind.Portal).Corner);
        Assert.AreEqual(SectorEdge.XpZn, both.Single(static triangle => triangle.Kind == TriangleKind.Solid).Corner);
        Assert.AreEqual(!isOneFace, deck.IsFaceDefined(PoolFixture.Edge, PoolFixture.Edge, SectorFace.Floor_Triangle2), "The room draws the second face only when the floor is not one face.");

        SurfaceTriangles open = SurfaceTriangles.Of(deck, 1, 1, floor: true)!;
        Assert.AreEqual((TriangleKind.Portal, TriangleKind.Portal, TriangleDifference.None), (open.First.Kind, open.Second.Kind, open.Difference));
    }

    private static (float X, float Z) CornerPosition(SectorEdge corner)
        => ((corner is SectorEdge.XpZn or SectorEdge.XpZp ? 3 : 2) * Level.SectorSizeUnit, (corner is SectorEdge.XnZp or SectorEdge.XpZp ? 3 : 2) * Level.SectorSizeUnit);

    private static SurfaceTriangles Floor(Action<RoomBuilder> shape)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Room", 5, 5);

        shape(room);
        builder.Build();

        return SurfaceTriangles.Of(room.Room, 2, 2, floor: true)!;
    }
}
