using System.IO;
using System.IO.Compression;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Lighting.Fog;

namespace TombLib.Data.Tests.LevelData.Lighting;

/// <summary>
/// The fog that <see cref="LevelFogReader"/> finds in the scripts of the games, which are text here or bytes that are damaged. <c>CompiledScriptFogTests</c> of TombLib.Tests has the ones that a
/// compiler makes.
/// </summary>
[TestClass]
public sealed class LevelFogReaderTests
{
    private const string Trx = """
        {
            // The values of the whole game.
            "fog_start": 3, "fog_color": "#FF8000",
            "title": {"path": "title.tr2", "fog_end": 6.5},
            "levels": [
                {"path": "data/First.phd", "fog_start": 5, "fog_end": 9, "fog_color": [0, 0.5, 1]},
                {"path": ["data/mod.tr2", "data/second.tr2"], fog_start: 40,},
                {"path": "bad.tr2", "fog_color": "red"},
            ],
            "cutscenes": [{"path": "cut1.tr2", "fog_end": 7}],
        }
        """;

    private const string Lua = """
        -- first.fog = Flow.Fog(Color.new(9, 9, 9), 9, 9)
        first = Level.new()
        first.levelFile = "Data\\First.ten"
        first.fog = Flow.Fog(Color.new(255, 0, 51), 2, 12.5)
        second = TEN.Flow.Level()
        second.fog = TEN.Flow.Fog.new(TEN.Color(0, 0, 0, 255), -1, 5)
        second.levelFile = 'Data/second.ten'
        level = Level.new()
        level.levelFile = "Data\\plain.ten"
        level = Level.new()
        level.levelFile = "Data\\none.ten"
        level.fog = Flow.Fog(Color.new(1, 2, 3), 0, 0)
        level = Level.new()
        level.levelFile = "Data\\computed.ten"
        level.fog = Flow.Fog(mist, 1, 5 * 2)
        level = Level.new()
        level.levelFile = "Data\\changed.ten"
        level.fog = Flow.Fog(Color.new(1, 2, 3), 1, 5)
        level.fog.maxDistance = far
        """;

    [TestMethod]
    [DataRow("first", 5.0f, 9.0f, "0 0.5 1", DisplayName = "The entry of the level")]
    [DataRow("SECOND", 30.0f, 30.0f, "1 0.5019608 0", DisplayName = "The entry, then the whole game, then the engine; the start is not behind the end")]
    [DataRow("title", 3.0f, 6.5f, "1 0.5019608 0", DisplayName = "The title")]
    [DataRow("cut1", 3.0f, 7.0f, "1 0.5019608 0", DisplayName = "A cutscene")]
    public void TheGameFlowOfTrx(string level, float start, float end, string color)
    {
        LevelFog fog = ReadTrx("cfg/tr2/gameflow.json5", Trx, TRVersion.Game.TR2X, level);

        Assert.AreEqual(LevelFogSource.Script, fog.Source);
        Assert.AreEqual((start, end), fog.Range);
        Assert.AreEqual(color, FormattableString.Invariant($"{fog.Color!.Value.X} {fog.Color.Value.Y} {fog.Color.Value.Z}"));
    }

    [TestMethod]
    public void AGameFlowOfTrxWithoutTheAnswer()
    {
        Assert.AreEqual(LevelFogSource.NotPlain, ReadTrx("cfg/tr2/gameflow.json5", Trx, TRVersion.Game.TR2X, "bad").Source);
        Assert.AreEqual(LevelFogSource.NoLevel, ReadTrx("cfg/tr2/gameflow.json5", Trx, TRVersion.Game.TR2X, "third").Source);
        Assert.AreEqual(LevelFogSource.NoScript, ReadTrx("cfg/tr2/gameflow.json5", "{ \"levels\": [", TRVersion.Game.TR2X, "first").Source);
        Assert.AreEqual(LevelFogSource.NoScript, ReadTrx("other/gameflow.json5", Trx, TRVersion.Game.TR2X, "first").Source);
    }

    [TestMethod]
    public void AGameFolderOfTrxWithSeveralGames()
    {
        using var folder = new GameFolder();
        folder.Write("cfg/tr1/gameflow.json5", """{"engine": 1, "levels": [{"path": "a.phd", "fog_end": 11}]}""");
        folder.Write("cfg/tr2/gameflow.json5", """{"engine": 2, "levels": [{"path": "a.tr2", "fog_end": 12}]}""");
        folder.Write("games/mine/gameflow.json5", """{"engine": 3, "levels": [{"path": "a.tr2", "fog_end": 13}]}""");

        Assert.AreEqual(11.0f, folder.Read(TRVersion.Game.TR1X, "a").Range?.End);
        Assert.AreEqual(12.0f, folder.Read(TRVersion.Game.TR2X, "a").Range?.End);
        Assert.AreEqual(13.0f, folder.Read(TRVersion.Game.TR3X, "a").Range?.End);
    }

    [TestMethod]
    public void OfTwoGamesOfOneEngine_TheOneWithTheLevelInItsFolderCounts()
    {
        using var folder = new GameFolder();
        folder.Write("games/tr1/gameflow.json5", """{"engine": 1, "levels": [{"path": "levels/level1.phd"}]}""");
        folder.Write("games/wolf/gameflow.json5", """{"engine": 1, "levels": [{"path": "levels/level1.phd", "fog_start": 2, "fog_end": 7}]}""");
        folder.Write("games/wolf2/gameflow.json5", """{"engine": 1, "levels": [{"path": "levels/level1.phd", "fog_start": 3, "fog_end": 8}]}""");

        Assert.AreEqual((22.0f, 30.0f), folder.Read(TRVersion.Game.TR1X, "games/tr1/levels/level1.phd").Range);
        Assert.AreEqual((2.0f, 7.0f), folder.Read(TRVersion.Game.TR1X, "games/wolf/levels/level1.phd").Range);
        Assert.AreEqual((3.0f, 8.0f), folder.Read(TRVersion.Game.TR1X, "games/wolf2/levels/level1.phd").Range);
        Assert.AreEqual((22.0f, 30.0f), folder.Read(TRVersion.Game.TR1X, "data/level1.phd").Range);
    }

    [TestMethod]
    [DataRow("""{"engine": 1, "levels": [{"path": "levels/other.phd"}]}""", LevelFogSource.NoLevel, DisplayName = "The game does not name the level")]
    [DataRow("""{"engine": 1, "levels": [""", LevelFogSource.NoScript, DisplayName = "The game flow is damaged")]
    public void ALevelInTheFolderOfAGameDoesNotGetTheFogOfAnotherGame(string gameFlow, LevelFogSource source)
    {
        using var folder = new GameFolder();
        folder.Write("games/tr1/gameflow.json5", """{"engine": 1, "levels": [{"path": "levels/level1.phd"}]}""");
        folder.Write("games/wolf/gameflow.json5", gameFlow);

        Assert.AreEqual(source, folder.Read(TRVersion.Game.TR1X, "games/wolf/levels/level1.phd").Source);
    }

    [TestMethod]
    [DataRow("data/level1.tr2")]
    [DataRow("cfg/tr2/levels/level1.tr2")]
    public void ACopyInAFolderBelowDoesNotCount(string level)
    {
        using var folder = new GameFolder();
        folder.Write("cfg/tr2/backup/gameflow.json5", """{"engine": 2, "levels": [{"path": "data/level1.tr2", "fog_end": 99}]}""");
        folder.Write("cfg/tr2/gameflow.json5", """{"engine": 2, "levels": [{"path": "data/level1.tr2", "fog_start": 2, "fog_end": 7}]}""");

        Assert.AreEqual((2.0f, 7.0f), folder.Read(TRVersion.Game.TR2X, level).Range);
    }

    [TestMethod]
    public void TheGameFlowOfTombEngine()
    {
        Assert.AreEqual(new LevelFog { Source = LevelFogSource.Script, Color = new Vector3(1.0f, 0.0f, 0.2f), Range = (2.0f, 12.5f) }, ReadLua("first"));
        Assert.AreEqual(new LevelFog { Source = LevelFogSource.Script, Color = Vector3.Zero, Range = (-1.0f, 5.0f) }, ReadLua("second"));
        Assert.AreEqual(new LevelFog { Source = LevelFogSource.Script }, ReadLua("plain"));
        Assert.AreEqual(new LevelFog { Source = LevelFogSource.Script }, ReadLua("none"));
        Assert.AreEqual(LevelFogSource.NotPlain, ReadLua("computed").Source);
        Assert.AreEqual(LevelFogSource.NotPlain, ReadLua("changed").Source);
        Assert.AreEqual(LevelFogSource.NoLevel, ReadLua("third").Source);
    }

    [TestMethod]
    [DataRow("TR1.zip", TRVersion.Game.TR1X, "title")]
    [DataRow("TR2X.zip", TRVersion.Game.TR2X, "title")]
    [DataRow("TR3X.zip", TRVersion.Game.TR3X, "level1")]
    [DataRow("TEN.zip", TRVersion.Game.TombEngine, "title")]
    public void TheScriptsOfNewProjects(string preset, TRVersion.Game version, string level)
    {
        using var folder = new GameFolder();
        ZipFile.ExtractToDirectory(Path.Combine(RepositoryLocator.FindRoot(), "TombIDE", "TombIDE", "TIDE", "Templates", "Presets", preset), folder.Path);

        LevelFog fog = LevelFogReader.Read(new LevelFogQuery(EngineSpec.Of(version).Fog, Path.Combine(folder.Path, "Engine"), string.Empty, level));

        Assert.AreEqual(LevelFogSource.Script, fog.Source);
        Assert.IsNull(fog.Color);
        Assert.AreEqual(version == TRVersion.Game.TombEngine ? null : (22.0f, 30.0f), fog.Range);
    }

    [TestMethod]
    public void AScriptThatIsMissingOrDamaged()
    {
        foreach (TRVersion.Game version in Enum.GetValues<TRVersion.Game>())
        {
            using var folder = new GameFolder();
            LevelFogSource missing = EngineSpec.Of(version).Fog.Script == FogScript.None ? LevelFogSource.NotScripted : LevelFogSource.NoScript;

            Assert.AreEqual(missing, folder.Read(version, "a").Source, version.ToString());
            Assert.AreEqual(missing, LevelFogReader.Read(new LevelFogQuery(EngineSpec.Of(version).Fog, string.Empty, string.Empty, string.Empty)).Source, version.ToString());
        }

        var random = new Random(1);

        for (int i = 0; i < 2000; i++)
        {
            using var file = new MemoryStream();
            byte[] data = new byte[random.Next(400)];
            random.NextBytes(data);

            // Small numbers in the header and the mark at the end lead further into the file.
            if (i % 2 == 0 && data.Length > 80)
            {
                data[9] = data[10] = 2;
                data[13] = data[15] = 0;
                BitConverter.TryWriteBytes(data.AsSpan(data.Length - 8), 0x454C474E);
                BitConverter.TryWriteBytes(data.AsSpan(data.Length - 4), random.Next(80));
            }

            var query = new LevelFogQuery(EngineSpec.Of(TRVersion.Game.TRNG).Fog, string.Empty, string.Empty, "a");
            Assert.AreNotEqual(LevelFogSource.NotScripted, Tr4ScriptFog.Read(data, query).Source);
        }
    }

    [TestMethod]
    public void TheQueryOfALevel()
    {
        var settings = new LevelSettings { GameVersion = TRVersion.Game.TRNG, LevelFilePath = Path.Combine(Path.GetTempPath(), "project", "level.prj2") };
        settings.GameDirectory = Path.Combine(Path.GetTempPath(), "game");
        settings.GameExecutableFilePath = Path.Combine(Path.GetTempPath(), "engine", "tomb4.exe");
        settings.GameLevelFilePath = Path.Combine(Path.GetTempPath(), "game", "data", "My.Level.tr4");

        LevelFogQuery query = LevelFogQuery.Create(settings);

        Assert.AreEqual("My.Level", query.LevelName);
        Assert.AreEqual(settings.GameLevelFilePath, query.LevelFilePath);
        Assert.AreEqual(Path.Combine(Path.GetTempPath(), "game"), query.GameDirectory);
        Assert.AreEqual(Path.Combine(Path.GetTempPath(), "engine"), query.ExecutableDirectory);
        Assert.AreEqual(query, LevelFogQuery.Create(settings));
    }

    private static LevelFog ReadTrx(string path, string text, TRVersion.Game version, string level)
    {
        using var folder = new GameFolder();
        folder.Write(path, text);
        return folder.Read(version, level);
    }

    private static LevelFog ReadLua(string level)
    {
        using var folder = new GameFolder();
        folder.Write("Scripts/Gameflow.lua", Lua);
        return folder.Read(TRVersion.Game.TombEngine, level);
    }

    private sealed class GameFolder : IDisposable
    {
        private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();

        public string Path
            => _folder.FullName;

        public void Write(string path, string text)
        {
            string file = System.IO.Path.Combine(Path, path);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
            File.WriteAllText(file, text);
        }

        public LevelFog Read(TRVersion.Game version, string level)
            => LevelFogReader.Read(new LevelFogQuery(EngineSpec.Of(version).Fog, Path, Path, System.IO.Path.GetFullPath(System.IO.Path.Combine(Path, level))));

        public void Dispose()
            => _folder.Delete(true);
    }
}
