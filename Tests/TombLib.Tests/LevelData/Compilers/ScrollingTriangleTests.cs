using System.Numerics;
using System.Reflection;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.LevelData.Compilers.Util;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The classic engines scroll the texture of a whole quad only, so a triangle that shows a texture that scrolls is a quad with two equal corners in the level file. That holds for the triangles of a static
/// mesh that is merged into its room, and for those of an object.
/// </summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class ScrollingTriangleTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR4, true)]
    [DataRow(TRVersion.Game.TR4, false)]
    [DataRow(TRVersion.Game.TR5, true)]
    [DataRow(TRVersion.Game.TR5, false)]
    [DataRow(TRVersion.Game.TRNG, true)]
    [DataRow(TRVersion.Game.TRNG, false)]
    public void ATriangleOfAStaticMeshIsAQuadThatShowsTheSamePart(TRVersion.Game version, bool merged)
    {
        for (int turn = 0; turn < 3; turn++)
        {
            Compiled compiled = Compile(version, AnimatedTextureAnimationType.UVRotate, merged, turn);

            Assert.AreEqual(merged ? 1 : 2, compiled.Quads.Count, $"Turn {turn}: a face of a room shows both sides, and a mesh has one for each side.");
            Assert.AreEqual(0, compiled.Triangles.Count, $"Turn {turn}: no triangle has the texture info of a quad.");

            foreach ((IReadOnlyList<ushort> vertices, int info) in compiled.Quads)
            {
                Assert.AreEqual(3, vertices.Distinct().Count(), $"Turn {turn}: two corners are the same.");
                AssertCorners(compiled, vertices, info, turn);
            }
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ATriangleWhoseTextureChangesFramesStaysATriangle(bool merged)
    {
        Compiled compiled = Compile(TRVersion.Game.TR4, AnimatedTextureAnimationType.Frames, merged, 0);

        Assert.AreEqual(0, compiled.Quads.Count);
        Assert.AreEqual(merged ? 1 : 2, compiled.Triangles.Count);

        foreach ((IReadOnlyList<ushort> vertices, int info) in compiled.Triangles)
            AssertCorners(compiled, vertices, info, 0);
    }

    [TestMethod]
    public void AScrollingPictureOfOneRowStaysAsItIs()
    {
        ImageC source = ImageC.CreateNew(8, 8);
        source.Fill(new ColorC(200, 100, 50, 255));

        ImageC picture = ScrollingPicture.Repeat(source, new VectorInt2(0, 2), new VectorInt2(8, 1));

        Assert.AreEqual(new VectorInt2(8, 1), picture.Size);
        Assert.AreEqual(source.GetPixel(4, 4), picture.GetPixel(4, 0));
    }

    // Every corner of the triangle shows the place in the texture that the mesh gives it. The corner that a quad has twice shows another place too.
    private static void AssertCorners(Compiled compiled, IReadOnlyList<ushort> vertices, int info, int turn)
    {
        Vector2[] shown = compiled.Infos[info];
        int first = vertices.Min();

        for (int corner = 0; corner < 3; corner++)
        {
            Vector2 expected = compiled.Polygon.Texture.GetTexCoord(corner) + new Vector2(0.0f, 128.0f);

            Assert.IsTrue(Enumerable.Range(0, vertices.Count).Any(i => vertices[i] - first == corner && Vector2.Distance(shown[i], expected) < 0.01f),
                $"Turn {turn}, corner {corner}: {expected} is expected, the face has {string.Join(", ", vertices.Zip(shown, (vertex, place) => $"{vertex - first} at {place}"))}.");
        }
    }

    private static Compiled Compile(TRVersion.Game version, AnimatedTextureAnimationType type, bool merged, int turn)
    {
        Room? room = null;
        Level level = CompileLevels.Build(builder => room = builder.AddRoom("Hall", 4, 4).Room, version);

        Assert.IsNotNull(room);

        LevelTexture texture = level.Settings.Textures[0];
        var set = new AnimatedTextureSet { Name = "Fall", AnimationType = type, Fps = 10.0f, UvRotate = 3 };

        for (int i = 0; i < 2; i++)
        {
            float left = i * 32.0f;
            set.Frames.Add(new AnimatedTextureFrame { Texture = texture, TexCoord0 = new(left, 128.0f), TexCoord1 = new(left + 32.0f, 128.0f), TexCoord2 = new(left + 32.0f, 160.0f), TexCoord3 = new(left, 160.0f) });
        }

        level.Settings.AnimatedTextureSets.Clear();
        level.Settings.AnimatedTextureSets.Add(set);
        level.Settings.RemapAnimatedTextures = true;

        // The mesh has a copy of the first frame, as an object whose texture was taken from the level.
        ImageC picture = ImageC.CreateNew(32, 32);
        picture.CopyFrom(0, 0, texture.Image, 0, 128, 32, 32);

        Vector2[] corners = [new(0.0f, 0.0f), new(32.0f, 0.0f), new(32.0f, 32.0f)];

        var polygon = new WadPolygon
        {
            Shape = WadPolygonShape.Triangle,
            Index0 = 0,
            Index1 = 1,
            Index2 = 2,
            Texture = new TextureArea
            {
                Texture = new WadTexture(picture),
                DoubleSided = true,
                TexCoord0 = corners[turn],
                TexCoord1 = corners[(turn + 1) % 3],
                TexCoord2 = corners[(turn + 2) % 3],
                TexCoord3 = corners[(turn + 2) % 3]
            }
        };

        WadMesh mesh = level.Settings.WadTryGetStatic(new WadStaticId(0)).Mesh;

        while (mesh.VertexPositions.Count > 3)
        {
            mesh.VertexPositions.RemoveAt(3);
            mesh.VertexNormals.RemoveAt(3);
            mesh.VertexColors.RemoveAt(3);
        }

        mesh.VertexPositions[0] = new Vector3(0.0f, 0.0f, 0.0f);
        mesh.VertexPositions[1] = new Vector3(256.0f, 0.0f, 0.0f);
        mesh.VertexPositions[2] = new Vector3(256.0f, 256.0f, 0.0f);
        mesh.Polys.Clear();
        mesh.Polys.Add(polygon);

        room.AddObject(level, new StaticInstance { WadObjectId = new WadStaticId(0), Position = new Vector3(1536.0f, 0.0f, 1536.0f) });

        if (merged)
            level.Settings.AutoStaticMeshMerges.Add(new AutoStaticMeshMergeEntry(0, true, false, false, false, level.Settings));

        Compiled? result = null;

        _ = CompiledLevel.Compile(level, compiler =>
        {
            TextureAnimations animations = Get<TextureAnimations>(Get<TexInfoManager>(compiler, "_textureInfoManager"), "_animations");
            Dictionary<int, Vector2[]> infos = animations.Shown.SelectMany(static animation => animation.Frames).ToDictionary(static frame => frame.TexInfoIndex, static frame => frame.AbsCoord);

            IEnumerable<tr_face4> quads = merged ? Get<Dictionary<Room, tr_room>>(compiler, "_tempRooms")[room].Quads : Get<List<tr_mesh>>(compiler, "_meshes").SelectMany(static item => item.TexturedQuads);
            IEnumerable<tr_face3> triangles = merged ? Get<Dictionary<Room, tr_room>>(compiler, "_tempRooms")[room].Triangles : Get<List<tr_mesh>>(compiler, "_meshes").SelectMany(static item => item.TexturedTriangles);

            result = new Compiled(
                polygon,
                infos,
                [.. quads.Where(face => infos.ContainsKey(GetInfo(face.Texture))).Select(static face => ((IReadOnlyList<ushort>)face.Vertices, GetInfo(face.Texture)))],
                [.. triangles.Where(face => infos.ContainsKey(GetInfo(face.Texture))).Select(static face => ((IReadOnlyList<ushort>)face.Vertices, GetInfo(face.Texture)))]);

            return string.Empty;
        });

        Assert.IsNotNull(result);

        return result;
    }

    // Without the bit for a face that shows both sides.
    private static int GetInfo(ushort texture)
        => texture & 0x7FFF;

    private static T Get<T>(object owner, string field)
        => (T)(owner.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(owner)
            ?? throw new InvalidOperationException($"The field {field} was not found; the test has to follow the change."));

    // The faces with the animation, and the corners in the texture of its texture infos.
    private sealed record Compiled(WadPolygon Polygon, IReadOnlyDictionary<int, Vector2[]> Infos, IReadOnlyList<(IReadOnlyList<ushort> Vertices, int Info)> Quads,
        IReadOnlyList<(IReadOnlyList<ushort> Vertices, int Info)> Triangles);
}
