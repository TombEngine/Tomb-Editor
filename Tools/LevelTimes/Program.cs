using LevelTimes.Generated;
using TombLib.LevelData;

namespace LevelTimes;

internal static class Program
{
    private const string Usage = """
        LevelTimes run <level.prj2> [<output file> [<report file>]]
        LevelTimes open <level.prj2> [<report file>]
        LevelTimes compare <old program folder> <new program folder> <level.prj2> [<pairs>]
        LevelTimes compare-open <old program folder> <new program folder> <level.prj2> [<pairs>]
        LevelTimes generate <folder> TRNG|TombEngine large|middle
        """;

    private static int Main(string[] args)
    {
        using var cancel = new CancellationTokenSource();

        // Ctrl+C reaches the programs that a comparison started too. This one goes on until it has cleaned up.
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cancel.Cancel();
        };

        try
        {
            return Run(args, cancel.Token);
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("Cancelled.");
            return 2;
        }
        catch (InvalidOperationException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 2;
        }
        catch (Exception exception)
        {
            // Caught, so that everything that a run has to clean up is cleaned up.
            Console.Error.WriteLine(exception);
            return 2;
        }
    }

    private static int Run(string[] args, CancellationToken cancelToken)
    {
        switch (args)
        {
            case ["run", string level, .. { Length: <= 2 } rest]:
                Build(Path.GetFullPath(level), rest, cancelToken);
                return 0;

            case ["open", string level, .. { Length: <= 1 } rest]:
                Open(Path.GetFullPath(level), rest, cancelToken);
                return 0;

            case ["compare" or "compare-open", string oldFolder, string newFolder, string level, .. { Length: <= 1 } rest]:
                int pairs = rest.Length > 0 ? int.Parse(rest[0]) : 5;
                return PairedRuns.Compare(oldFolder, newFolder, Path.GetFullPath(level), pairs, onlyOpening: args[0] == "compare-open", cancelToken) ? 0 : 1;

            case ["generate", string folder, string version, "large" or "middle"]:
                string path = GeneratedLevel.Write(Path.GetFullPath(folder), Enum.Parse<TRVersion.Game>(version), isLarge: args[3] == "large");
                Console.WriteLine(path);
                return 0;

            default:
                Console.Error.WriteLine(Usage);
                return 2;
        }
    }

    private static void Open(string level, string[] paths, CancellationToken cancelToken)
    {
        LevelReport report = LevelRun.Measure(level, outputPath: null, cancelToken);

        report.Print(Console.Out);

        if (paths.Length > 0)
            report.Write(paths[0]);
    }

    private static void Build(string level, string[] paths, CancellationToken cancelToken)
    {
        // Without a path the built file goes away with the measurement, so that a build in the game folder stays.
        string output = paths.Length > 0 ? Path.GetFullPath(paths[0]) : Path.GetTempFileName();

        try
        {
            LevelReport report = LevelRun.Measure(level, output, cancelToken);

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
