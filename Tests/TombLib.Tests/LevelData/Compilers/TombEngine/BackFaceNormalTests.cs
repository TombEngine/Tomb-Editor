using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers.TombEngine;

/// <summary>
/// A texture on both sides makes two faces with the same vertices. TombEngine lights each of them by the normals of its corners, so the back
/// needs the normals of the front turned around. The texture lies on the back as it does on the front, so the tangents and binormals are the same.
/// </summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class BackFaceNormalTests
{
    private const int Click = Level.FullClickHeight;
    private const uint PaneId = 40;

    [TestMethod]
    [DataRow(TombEnginePolygonShape.Quad)]
    [DataRow(TombEnginePolygonShape.Triangle)]
    public void TheBackOfARoomFaceLooksTheOtherWay(TombEnginePolygonShape shape)
        => AssertBacksLookTheOtherWay(Compile(isPaneOnly: false), shape);

    [TestMethod]
    [DataRow(TombEnginePolygonShape.Quad)]
    [DataRow(TombEnginePolygonShape.Triangle)]
    public void TheBackOfAMergedStaticLooksTheOtherWay(TombEnginePolygonShape shape)
        => AssertBacksLookTheOtherWay(Compile(isPaneOnly: true), shape);

    // Two halls with a hill and a sloped triangle, joined by a portal, or a hall without textures on its faces in which a merged pane stands.
    private static List<TombEnginePolygon> Compile(bool isPaneOnly)
    {
        Room? hall = null;

        Level level = CompileLevels.Build(builder =>
        {
            RoomBuilder first = builder.AddRoom("Hall", 6, 6)
                .FloorCorners(2, 2, 2 * Click, 0, 0, 0)
                .FloorCorners(3, 3, Click, Click, 0, 0);

            RoomBuilder second = builder.AddRoom("Next", 6, 6, new VectorInt3(4, 0, 0));
            first.Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, second.Room);
            hall = first.Room;

            if (isPaneOnly)
                AddPane(builder.Level.Settings, first);
        }, TRVersion.Game.TombEngine);

        foreach (Room room in level.ExistingRooms)
        {
            foreach (Sector sector in room.Sectors)
            {
                foreach ((SectorFace face, TextureArea texture) in sector.GetFaceTextures().ToList())
                    sector.SetFaceTexture(face, isPaneOnly ? TextureArea.None : texture with { DoubleSided = true });
            }

            room.Rebuild(relight: false);
        }

        return CompiledRooms.Of(level).TombEngine(hall!).Polygons;
    }

    private static void AddPane(LevelSettings settings, RoomBuilder room)
    {
        WadTexture picture = WadFixture.CheckerTexture(32, 32);
        WadStatic pane = WadFixture.Static(PaneId, picture, WadMeshLightingType.VertexColors);
        WadMesh mesh = pane.Mesh;

        // A pane of one quad and one triangle beside it.
        mesh.VertexPositions.Clear();
        mesh.VertexPositions.AddRange([new(0, 0, 0), new(0, 256, 0), new(256, 256, 0), new(256, 0, 0), new(512, 0, 128), new(512, 256, 128)]);
        mesh.Polys.RemoveAt(2);

        for (int i = 0; i < mesh.Polys.Count; i++)
        {
            WadPolygon polygon = mesh.Polys[i];
            polygon.Texture.DoubleSided = true;

            if (polygon.IsTriangle)
                (polygon.Index0, polygon.Index1, polygon.Index2) = (3, 2, 4);

            mesh.Polys[i] = polygon;
        }

        var wad = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
        wad.Statics.Add(new WadStaticId(PaneId), pane);

        settings.Wads.Add(InMemoryWad.Create(wad));
        settings.AutoStaticMeshMerges.Add(new AutoStaticMeshMergeEntry(PaneId, true, false, false, false, settings));

        room.Add(new StaticInstance { WadObjectId = new WadStaticId(PaneId), Position = new Vector3(3000.0f, 300.0f, 3000.0f), RotationY = 30.0f });
    }

    private static void AssertBacksLookTheOtherWay(List<TombEnginePolygon> polygons, TombEnginePolygonShape shape)
    {
        List<TombEnginePolygon> faces = polygons.FindAll(polygon => polygon.Shape == shape);
        Assert.AreNotEqual(0, faces.Count, "There are faces of this shape.");

        foreach (TombEnginePolygon face in faces)
        {
            TombEnginePolygon other = faces.Single(polygon => IsOtherSide(face, polygon));

            for (int corner = 0; corner < face.Indices.Count; corner++)
            {
                int otherCorner = other.Indices.IndexOf(face.Indices[corner]);

                Assert.AreEqual(1.0f, face.Normals[corner].Length(), 0.001f, "The normal of a corner has a direction.");
                Assert.IsTrue(Vector3.Dot(face.Normals[corner], face.Normal) < 0.0f, "A corner looks to the side that its face is seen from.");
                AssertClose(-face.Normals[corner], other.Normals[otherCorner]);
                Assert.AreEqual(face.TextureCoordinates[corner], other.TextureCoordinates[otherCorner], "The texture lies on both sides alike.");
                AssertClose(face.Tangents[corner], other.Tangents[otherCorner]);
                AssertClose(face.Binormals[corner], other.Binormals[otherCorner]);
            }
        }
    }

    // Whether two faces have the same corners in the opposite order, whichever comes first.
    private static bool IsOtherSide(TombEnginePolygon face, TombEnginePolygon other)
    {
        int count = face.Indices.Count;
        int start = other.Indices.IndexOf(face.Indices[0]);

        return start >= 0 && Enumerable.Range(0, count).All(i => face.Indices[i] == other.Indices[(start - i + count) % count]);
    }

    private static void AssertClose(Vector3 expected, Vector3 actual)
        => Assert.IsTrue(Vector3.Distance(expected, actual) < 0.001f, $"Expected {expected}, but it is {actual}.");
}
