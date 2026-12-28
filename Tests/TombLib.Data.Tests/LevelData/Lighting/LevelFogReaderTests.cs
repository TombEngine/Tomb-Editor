using System.IO;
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
    [TestMethod]
    public void AScriptThatIsMissingOrDamaged()
    {
        foreach (TRVersion.Game version in Enum.GetValues<TRVersion.Game>())
        {
            using var folder = new GameFolder();
            LevelFogSource missing = EngineSpec.Of(version).Fog.Script is not (FogScript.Tr4Script or FogScript.TrngScript) ? LevelFogSource.NotScripted : LevelFogSource.NoScript;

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
        Assert.AreEqual(Path.Combine(Path.GetTempPath(), "game"), query.GameDirectory);
        Assert.AreEqual(Path.Combine(Path.GetTempPath(), "engine"), query.ExecutableDirectory);
        Assert.AreEqual(query, LevelFogQuery.Create(settings));
    }

    private sealed class GameFolder : IDisposable
    {
        private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();

        public LevelFog Read(TRVersion.Game version, string level)
            => LevelFogReader.Read(new LevelFogQuery(EngineSpec.Of(version).Fog, _folder.FullName, _folder.FullName, level));

        public void Dispose()
            => _folder.Delete(true);
    }
}
