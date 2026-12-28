using LevelTimes.Generated;
using TombLib.LevelData;

namespace LevelTimes;

internal static class Program
{
    private const string Usage = """
        LevelTimes run <level.prj2> [<output file> [<report file>]]
        LevelTimes open <level.prj2> [<report file>]
        LevelTimes compare <old program folder> <new program folder> <level.prj2> [<pairs> [<result file>]]
        LevelTimes compare-open <old program folder> <new program folder> <level.prj2> [<pairs> [<result file>]]
        LevelTimes generate <folder> TRNG|TombEngine large|middle
        """;

    private static int Main(string[] args)
    {
        using var cancellation = new Cancellation();

        try
        {
            return Run(args, cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            PrintError("Cancelled.");
            return 2;
        }
        catch (InvalidOperationException exception)
        {
            PrintError(exception.Message);
            return 2;
        }
        catch (Exception exception)
        {
            // Caught, so that everything that a run has to clean up is cleaned up.
            PrintError(exception.ToString());
            return 2;
        }
    }

    private static void PrintError(string message)
    {
        try
        {
            Console.Error.WriteLine(message);
        }
        catch (IOException)
        {
            // The window is closed.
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

            case ["compare" or "compare-open", string oldFolder, string newFolder, string level, .. { Length: <= 2 } rest]:
                int pairs = 5;

                if (rest.Length > 0 && !(int.TryParse(rest[0], out pairs) && pairs > 0))
                    throw new InvalidOperationException($"The number of pairs has to be 1 or more, and not {rest[0]}.");

                return PairedRuns.Compare(oldFolder, newFolder, Path.GetFullPath(level), pairs, rest.ElementAtOrDefault(1), onlyOpening: args[0] == "compare-open", cancelToken) ? 0 : 1;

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
