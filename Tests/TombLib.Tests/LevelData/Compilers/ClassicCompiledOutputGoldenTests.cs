using System.Collections.Concurrent;
using System.IO;
using System.Text;
using TestSupport;
using TombLib.LevelData;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The level files that the classic compiler writes for small levels built in code (floors, ceilings, slopes, diagonal splits, walls, water, portals,
/// flip rooms, ghost blocks, shading and objects), compiled for every classic game version and compared with goldens. They lock the compiled output
/// before the compilers share code, so a change of one byte is seen.
/// </summary>
/// <remarks>
/// The sections of the compiler's intermediate lists are the same on every platform and are compared everywhere. The checksums of the whole file and of
/// its blocks hold pages decoded through GDI+ and exact float bits; they are compared on Windows only and are written there.
/// Until a Windows golden is committed, its test ends inconclusive on Windows too.
/// </remarks>
[TestClass]
[DoNotParallelize]
public class ClassicCompiledOutputGoldenTests
{
    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Tests", "LevelData", "Compilers", "Goldens");
    private static readonly ConcurrentDictionary<(string Level, TRVersion.Game Version), CompiledOutput> s_outputs = new();

    public static IEnumerable<object[]> Levels
        => CompileLevels.Names.Select(name => new object[] { name });

    private static IEnumerable<TRVersion.Game> Versions
        => Enum.GetValues<TRVersion.Game>().Where(version => version != TRVersion.Game.TombEngine);

    [TestMethod]
    [DynamicData(nameof(Levels), DynamicDataSourceType.Property)]
    public void TheCompiledSectionsOfEveryClassicVersionAreWhatTheGoldenSays(string levelName)
        => Golden.Verify(s_goldenFolder, levelName + ".classic", Describe(levelName, output => output.Portable));

    [TestMethod]
    [TestCategory("WindowsGolden")]
    [DynamicData(nameof(Levels), DynamicDataSourceType.Property)]
    public void TheCompiledFilesOfEveryClassicVersionAreWhatTheWindowsGoldenSays(string levelName)
    {
        if (!OperatingSystem.IsWindows())
            Assert.Inconclusive("The whole level files hold pages decoded through GDI+; their goldens are written and compared on Windows.");

        Golden.VerifyOnceWritten(s_goldenFolder, levelName + ".classic", Describe(levelName, output => output.WindowsOnly), ".windows.txt", "on Windows");
    }

    private static string Describe(string levelName, Func<CompiledOutput, string> part)
    {
        var text = new StringBuilder();

        foreach (TRVersion.Game version in Versions)
        {
            CompiledOutput output = s_outputs.GetOrAdd((levelName, version), key => Compile(key.Level, key.Version));

            text.AppendLine("== " + version + " ==");
            text.Append(part(output));
            text.AppendLine();
        }

        return text.ToString();
    }

    private static CompiledOutput Compile(string levelName, TRVersion.Game version)
    {
        Level level = CompileLevels.Build(levelName, version);
        return CompiledOutput.Of(level, game => CompileLevels.FillGameFolder(levelName, level, game));
    }
}
