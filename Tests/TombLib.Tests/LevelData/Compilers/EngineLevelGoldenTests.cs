using System.IO;
using System.Text;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The level file of every engine, part by part, for two small levels that have something of everything whose compiling differs between the engines. A comparison with an engine in the compilers
/// that gives another answer changes a part of the golden of that engine, and the part says what the comparison is about.
/// </summary>
/// <remarks>
/// <para>
/// The file of Tomb Engine holds exact float bits and pictures in the form that the picture library of the platform writes, so its lists and decoded pictures are compared instead (<see cref="CompiledOutput"/>).
/// </para>
/// <para>It is not run in parallel: a compile changes the working folder of the process.</para>
/// </remarks>
[TestClass]
[DoNotParallelize]
public partial class EngineLevelGoldenTests
{
    private static readonly string s_goldens = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Tests", "LevelData", "Compilers", "Goldens");

    // The parts that come from pictures which the platform draws are compared by their sizes. Scrolling textures are drawn by it too, and with them the pages that hold them.
    private static readonly string[] s_drawnParts = ["8-bit textures", "palette", "light map", "font and sky textures"];
    private static readonly string[] s_partsOfDrawnTextures = [.. s_drawnParts, "32-bit textures", "16-bit textures"];

    public static IEnumerable<object[]> Engines
        => EngineTable.Engines.Select(static engine => new object[] { engine });

    [TestMethod]
    [DynamicData(nameof(Engines))]
    public void ThePartsOfTheLevelFile_StayAsTheyAre(TRVersion.Game engine)
        => Golden.Verify(s_goldens, "EngineLevel." + engine, Describe(engine));

    internal static string Describe(TRVersion.Game engine)
    {
        var text = new StringBuilder();

        text.AppendLine("== a level with a room for every thing ==");
        DescribeLevel(text, CompileLevels.Build(EngineRulesGoldenTests.AddThings, engine), s_drawnParts);
        text.AppendLine();
        text.AppendLine("== a level with connected rooms, faces of all kinds and other options ==");
        DescribeLevel(text, BuildConnectedLevel(engine), s_partsOfDrawnTextures, static (level, folder) => AddSounds(level, folder));

        if (engine != TRVersion.Game.TombEngine)
        {
            text.AppendLine();
            text.AppendLine("== the light map of a palette ==");
            text.AppendLine(CompilerStateText.Summary(LightMapOf(engine)));
        }

        return text.ToString();
    }

    private static void DescribeLevel(StringBuilder text, Level level, IReadOnlyCollection<string> partsBySize, Action<Level, string>? fillGameFolder = null)
    {
        if (level.IsTombEngine)
        {
            text.Append(WithoutDetails(CompiledOutput.Of(level, folder => fillGameFolder?.Invoke(level, folder)).Portable));
            return;
        }

        TRVersion.Game engine = level.Settings.GameVersion;
        List<string> rooms = [];
        string sounds = string.Empty;

        CompiledLevel compiled = CompiledLevel.Compile(level, compiler =>
        {
            rooms.AddRange(((Room?[])CompilerStateText.RequiredField(compiler, "_sortedRooms")).OfType<Room>().Select(static room => room.Name));

            // The samples of TR5 are packed by the audio codecs of Windows, so its level is compiled without sounds. The rest that it has for sounds is made here.
            if (engine == TRVersion.Game.TR5 && fillGameFolder is not null)
                sounds = CompilerStateText.Summary(SoundTablesOf(level, compiler));

            return string.Empty;
        }, folder => fillGameFolder?.Invoke(level, folder));

        text.AppendLine("warnings: " + Invariant.I(compiled.Warnings.Count));

        foreach (string warning in compiled.Warnings)
            text.AppendLine("  " + warning);

        foreach ((string name, byte[] bytes) in ClassicLevelFile.PartsOf(engine, compiled.File, rooms))
            text.AppendLine(name + ": " + (partsBySize.Contains(name) ? "bytes=" + Invariant.I(bytes.Length) + ", drawn by the platform" : CompilerStateText.Summary(bytes)));

        if (sounds.Length > 0)
            text.AppendLine("sound tables with sounds: " + sounds);
    }

    private static byte[] SoundTablesOf(Level level, LevelCompiler compiler)
    {
        AddSounds(level, level.Settings.GameDirectory, alsoForTr5: true);
        _ = CompilerStateText.Call(compiler, "PrepareSoundsData");

        return CompilerStateText.Written(writer => CompilerStateText.Call(compiler, "WriteSoundMetadata", writer));
    }

    // The light map of a level comes from its palette, which the platform draws, so the map of a palette that is made here is asked for.
    private static byte[] LightMapOf(TRVersion.Game engine)
    {
        const int colors = 256;
        var palette = new tr_color[colors];

        for (int i = 0; i < colors; i++)
            palette[i] = new tr_color { Red = (byte)(i / 4), Green = (byte)(i % 64), Blue = (byte)(63 - i / 4) };

        using var compiler = new LevelCompilerClassicTR(new LevelBuilder(engine).Level, Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")), new CollectingProgressReporter());

        return (byte[]?)CompilerStateText.Call(compiler, "CalculateLightmap", palette) ?? [];
    }

    // Takes the lines below the parts of a list, such as the fields of a room, together to one checksum.
    private static string WithoutDetails(string output)
    {
        const string detail = "    ";
        var text = new StringBuilder();
        List<string> details = [];

        foreach (string line in Golden.Normalize(output).TrimEnd('\n').Split('\n').Append(string.Empty))
        {
            if (line.StartsWith(detail, StringComparison.Ordinal))
            {
                details.Add(line);
                continue;
            }

            if (details.Count > 0)
                text.AppendLine(detail + TextChecksum.OfLines(details));

            details.Clear();
            text.AppendLine(line);
        }

        return text.ToString().TrimEnd() + Environment.NewLine;
    }
}
