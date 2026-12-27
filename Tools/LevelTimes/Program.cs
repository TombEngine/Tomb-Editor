using LevelTimes.Generated;
using TombLib.LevelData;

namespace LevelTimes;

internal static class Program
{
    private const string Usage = """
        LevelTimes run <level.prj2> [<output file> [<report file>]]
        LevelTimes compare <old program folder> <new program folder> <level.prj2> [<pairs>]
        LevelTimes generate <folder> TRNG|TombEngine large|middle
        """;

    private static int Main(string[] args)
    {
        switch (args)
        {
            case ["run", string level, .. { Length: <= 2 } rest]:
                Run(Path.GetFullPath(level), rest);
                return 0;

            case ["compare", string oldFolder, string newFolder, string level]:
                return PairedRuns.Compare(oldFolder, newFolder, Path.GetFullPath(level), pairs: 5) ? 0 : 1;

            case ["compare", string oldFolder, string newFolder, string level, string pairs]:
                return PairedRuns.Compare(oldFolder, newFolder, Path.GetFullPath(level), int.Parse(pairs)) ? 0 : 1;

            case ["generate", string folder, string version, "large" or "middle"]:
                string path = GeneratedLevel.Write(Path.GetFullPath(folder), Enum.Parse<TRVersion.Game>(version), isLarge: args[3] == "large");
                Console.WriteLine(path);
                return 0;

            default:
                Console.Error.WriteLine(Usage);
                return 2;
        }
    }

    private static void Run(string level, string[] paths)
    {
        // Without a path the built file goes away with the measurement, so that a build in the game folder stays.
        string output = paths.Length > 0 ? Path.GetFullPath(paths[0]) : Path.GetTempFileName();

        try
        {
            LevelReport report = LevelRun.Measure(level, output);

            report.Print(Console.Out);

            if (paths.Length > 1)
                report.Write(paths[1]);
        }
        finally
        {
            if (paths.Length == 0)
                File.Delete(output);
        }
    }
}
