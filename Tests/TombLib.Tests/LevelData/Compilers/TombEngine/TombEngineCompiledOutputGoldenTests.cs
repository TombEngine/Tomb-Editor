using System.Collections.Concurrent;
using System.IO;
using TestSupport;
using TombLib.LevelData;

namespace TombLib.Tests.LevelData.Compilers.TombEngine;

/// <summary>
/// The level files that the TombEngine compiler writes for small levels built in code (floors, ceilings, slopes, diagonal splits, walls, water, portals,
/// flip rooms, ghost blocks, shading and objects), compared with goldens. They lock the compiled output before the compilers share code, so a change of
/// one byte is seen.
/// </summary>
/// <remarks>
/// The sections of the compiler's intermediate lists and the decoded pixels of the texture atlases are the same on every platform and are compared
/// everywhere. The checksums of the whole file and of its blocks hold the sky page decoded through GDI+ and exact float bits, and the textures compressed
/// by DirectXTex exist on Windows only; they are compared on Windows only and are written there.
/// Until a Windows golden is committed, its test ends inconclusive on Windows too.
/// </remarks>
[TestClass]
[DoNotParallelize]
public class TombEngineCompiledOutputGoldenTests
{
    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Tests", "LevelData", "Compilers", "TombEngine", "Goldens");
    private static readonly ConcurrentDictionary<string, CompiledOutput> s_outputs = new();

    public static IEnumerable<object[]> Levels
        => CompileLevels.Names.Select(name => new object[] { name });

    [TestMethod]
    [DynamicData(nameof(Levels), DynamicDataSourceType.Property)]
    public void TheCompiledSectionsAreWhatTheGoldenSays(string levelName)
        => Golden.Verify(s_goldenFolder, levelName + ".tombengine", Compile(levelName).Portable);

    [TestMethod]
    [TestCategory("WindowsGolden")]
    [DynamicData(nameof(Levels), DynamicDataSourceType.Property)]
    public void TheCompiledFileIsWhatTheWindowsGoldenSays(string levelName)
    {
        if (!OperatingSystem.IsWindows())
            Assert.Inconclusive("The whole level file holds the sky page decoded through GDI+; its goldens are written and compared on Windows.");

        Golden.VerifyOnceWritten(s_goldenFolder, levelName + ".tombengine", Compile(levelName).WindowsOnly, ".windows.txt", "on Windows");
    }

    [TestMethod]
    [TestCategory("WindowsGolden")]
    public void TheFileWithTexturesCompressedByDirectXTexIsWhatTheWindowsGoldenSays()
    {
        if (!OperatingSystem.IsWindows())
            Assert.Inconclusive("DirectXTex compresses the textures on Windows only.");

        Golden.VerifyOnceWritten(s_goldenFolder, "Objects.tombengine.compressed", Compile("Objects", compressTextures: true).WindowsOnly, ".windows.txt",
            "on Windows");
    }

    private static CompiledOutput Compile(string levelName)
        => s_outputs.GetOrAdd(levelName, name => Compile(name, compressTextures: false));

    private static CompiledOutput Compile(string levelName, bool compressTextures)
    {
        Level level = CompileLevels.Build(levelName, TRVersion.Game.TombEngine);
        level.Settings.CompressTextures = compressTextures;

        return CompiledOutput.Of(level, game => CompileLevels.FillGameFolder(levelName, level, game));
    }
}
