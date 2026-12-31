using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Engines;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>The warnings about a level that has more of something than the tables of its engine hold. What just fits has no warning.</summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class ClassicLimitTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 256)]
    [DataRow(TRVersion.Game.TR2, 256)]
    [DataRow(TRVersion.Game.TR3, 256)]
    [DataRow(TRVersion.Game.TR4, 256)]
    [DataRow(TRVersion.Game.TR5, 256)]
    [DataRow(TRVersion.Game.TRNG, 1024)]
    [DataRow(TRVersion.Game.TRNGCE, 1024)]
    public void MoreMoveablesThanTheEngineHasPlacesFor_AreAWarning(TRVersion.Game version, int places)
    {
        string expected = $"Level has more than {places} moveables";

        Assert.IsFalse(WarningsWithMoveables(version, places).Any(text => text.Contains(expected, StringComparison.Ordinal)), "They just fit.");
        Assert.IsTrue(WarningsWithMoveables(version, places + 1).Any(text => text.Contains(expected, StringComparison.Ordinal)), "One is too many.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    public void AsManyMoveablesAsSavedGamesTake_AreNoWarning(TRVersion.Game version)
    {
        Assert.AreEqual(0, WarningsWithMoveables(version, 256).Count);
        Assert.IsTrue(WarningsWithMoveables(version, 257).Any(static text => text.Contains("Moveable count is beyond 256", StringComparison.Ordinal)));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 1500)]
    [DataRow(TRVersion.Game.TR2, 1500)]
    [DataRow(TRVersion.Game.TR3, 1500)]
    [DataRow(TRVersion.Game.TR4, 8192)]
    [DataRow(TRVersion.Game.TRNG, 8192)]
    [DataRow(TRVersion.Game.TRNGCE, 8192)]
    public void MoreVerticesInARoomThanTheEngineHasPlacesFor_AreAWarning(TRVersion.Game version, int places)
    {
        Assert.AreEqual(0, WarningsWithVertices(version, places).Count, "They just fit.");

        string warning = WarningsWithVertices(version, places + 1).Single();

        StringAssert.Contains(warning, $"Room 'Big' has {places + 1} vertices");
        StringAssert.Contains(warning, $"room for {places}");
    }

    [TestMethod]
    public void TheWarningAboutVerticesInTr3_NamesTheExeWithMoreRoom()
    {
        const string Note = "The TR3 exe that comes with Tomb Editor has room for 12000";

        StringAssert.Contains(WarningsWithVertices(TRVersion.Game.TR3, 1501).Single(), Note);
        Assert.IsFalse(WarningsWithVertices(TRVersion.Game.TR2, 1501).Single().Contains(Note, StringComparison.Ordinal), "Only TR3 has such an exe.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TR1X)]
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TR3X)]
    public void AnEngineWithMoreRoomForVertices_HasNoWarning(TRVersion.Game version)
        => Assert.AreEqual(0, WarningsWithVertices(version, 9000).Count);

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    public void TheVertexOfEachRoomSprite_CountsToo(TRVersion.Game version)
    {
        Assert.AreEqual(0, WarningsWithVertices(version, 1498, sprites: 2).Count, "They just fit.");
        StringAssert.Contains(WarningsWithVertices(version, 1498, sprites: 3).Single(), "has 1501 vertices");
    }

    [TestMethod]
    public void MoreTextureInfosThanARoomFaceCanName_AreAWarningThatSaysWhatHappens()
    {
        // The engine with the fewest, because so many different textures take long to pack.
        string warning = WarningsWithTextureInfos(TRVersion.Game.TR1, 1900).Single();

        StringAssert.Contains(warning, "TR1 has room for 1800");
        StringAssert.Contains(warning, "those of rooms, may show wrong textures");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, false)]
    [DataRow(TRVersion.Game.TRNG, true)]
    [DataRow(TRVersion.Game.TRNGCE, false)]
    public void TheWarningAboutTextureInfos_NamesTheSettingOfTheScriptWhereItWorks(TRVersion.Game version, bool hasSetting)
    {
        // Asked without a level, because so many different textures take minutes to pack.
        EngineSpec engine = EngineSpec.Of(version);
        int limit = engine.LimitOf(Limit.TexInfos);
        string? warning = TextureInfoLimit.Warning(engine, limit + 1, limit);

        Assert.IsNull(TextureInfoLimit.Warning(engine, limit, limit), "They just fit.");
        Assert.IsNotNull(warning);
        StringAssert.Contains(warning, "has room for 16384");
        Assert.AreEqual(hasSetting, warning.Contains("SET_ACCEPT_EXTRA_TAILINFOS", StringComparison.Ordinal), warning);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR3X)]
    [DataRow(TRVersion.Game.TRNG)]
    public void ARoomOf32Sectors_IsNoWarning_AndOneOf33Is(TRVersion.Game version)
    {
        Assert.AreEqual(0, WarningsWithARoomOf(version, 32).Count, "Its far wall stands at 31744, which fits.");

        string warning = WarningsWithARoomOf(version, 33).Single();

        StringAssert.Contains(warning, "33 by 4 sectors");
        StringAssert.Contains(warning, "room for 32 on a side");
    }

    private static IReadOnlyList<string> WarningsWithARoomOf(TRVersion.Game version, int sectors)
        => WarningsAbout(CompileLevels.Build(builder => builder.AddRoom("Long", sectors, 4), version), " sectors");

    // A level whose static mesh shows a number of different areas of one texture.
    private static IReadOnlyList<string> WarningsWithTextureInfos(TRVersion.Game version, int count)
    {
        Level level = CompileLevels.Build(static builder => builder.AddRoom("Room", 4, 4), version);
        WadMesh mesh = level.Settings.WadTryGetStatic(new WadStaticId(0)).Mesh;
        WadTexture texture = WadFixture.GradientTexture(256, 256);
        WadPolygon first = mesh.Polys.First(static poly => poly.IsTriangle);

        for (int i = 0; i < count; i++)
        {
            var corner = new Vector2(i % 128, i / 128);

            first.Texture = new TextureArea
            {
                Texture = texture,
                TexCoord0 = corner,
                TexCoord1 = corner + new Vector2(64.0f, 0.0f),
                TexCoord2 = corner + new Vector2(0.0f, 64.0f),
                TexCoord3 = corner + new Vector2(0.0f, 64.0f)
            };

            mesh.Polys.Add(first);
        }

        return WarningsAbout(level, " texture infos");
    }

    private static IReadOnlyList<string> WarningsWithMoveables(TRVersion.Game version, int count)
    {
        // Lara is one of them.
        Level level = CompileLevels.Build(builder =>
        {
            RoomBuilder room = builder.AddRoom("Room", 4, 4);

            for (int i = 1; i < count; i++)
                room.Add(new MoveableInstance { WadObjectId = new WadMoveableId(CompileLevels.SecondMoveableId), Position = new Vector3(1536.0f, 0.0f, 1536.0f) });
        }, version);

        return WarningsAbout(level, " moveables. ", "Moveable count");
    }

    // A room with a number of vertices: those of its faces, and the rest from a static mesh that is merged into it.
    private static IReadOnlyList<string> WarningsWithVertices(TRVersion.Game version, int count, int sprites = 0)
    {
        Room? big = null;

        Level level = CompileLevels.Build(builder =>
        {
            RoomBuilder room = builder.AddRoom("Big", 4, 4);
            big = room.Room;

            for (int i = 0; i < sprites; i++)
                room.Add(new SpriteInstance { Sequence = (int)WadFixture.SpriteSequenceId, Position = new Vector3(1536.0f, 256.0f, 1536.0f) });
        }, version);

        Assert.IsNotNull(big);
        big.GetGeometryStatistics(out int own, out _);
        big.AddObject(level, new StaticInstance { WadObjectId = new WadStaticId(0), Position = new Vector3(1536.0f, 0.0f, 1536.0f) });
        level.Settings.AutoStaticMeshMerges.Add(new AutoStaticMeshMergeEntry(0, true, false, false, false, level.Settings));

        WadMesh mesh = level.Settings.WadTryGetStatic(new WadStaticId(0)).Mesh;

        while (mesh.VertexPositions.Count < count - own)
        {
            mesh.VertexPositions.Add(mesh.VertexPositions[0]);
            mesh.VertexNormals.Add(mesh.VertexNormals[0]);
            mesh.VertexColors.Add(mesh.VertexColors[0]);
        }

        return WarningsAbout(level, " vertices");
    }

    private static IReadOnlyList<string> WarningsAbout(Level level, params string[] words)
        => [.. CompiledLevel.Compile(level, static _ => string.Empty).Warnings.Where(text => words.Any(word => text.Contains(word, StringComparison.Ordinal)))];
}
