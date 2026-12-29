using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LevelTimes;

/// <summary>
/// Measures one level with two builds of the program by turns, each run in a process of its own, prints the median of each step for both, and compares the level files and the messages.
/// </summary>
internal static class PairedRuns
{
    // The TombEngine level file starts with a mark, the version of the compiler and a number made of the machine name, which is another one in each process.
    private static readonly byte[] s_tombEngineMark = [0x54, 0x45, 0x4E, 0x00];
    private static readonly Range s_machineNumber = 8..12;

    /// <summary>Runs the pairs and prints the result.</summary>
    /// <param name="oldFolder">The folder of the program built with the old libraries.</param>
    /// <param name="newFolder">The folder of the program built with the new libraries.</param>
    /// <param name="levelPath">The path of the .prj2 file.</param>
    /// <param name="pairs">The number of pairs that count. One more pair runs before them, so that both sides find the files in the memory of the system.</param>
    /// <param name="resultPath">The path of the text file for the result, which must not exist, or <see langword="null"/> for one beside the level.</param>
    /// <param name="onlyOpening">Whether the level is only opened and not built, so that there is no level file to compare.</param>
    /// <param name="cancelToken">Ends the comparison.</param>
    /// <returns><see langword="true"/> when every level file and every list of messages is the same.</returns>
    public static bool Compare(string oldFolder, string newFolder, string levelPath, int pairs, string? resultPath, bool onlyOpening, CancellationToken cancelToken)
    {
        if (onlyOpening && !(CanOpen(oldFolder) && CanOpen(newFolder)))
            throw new InvalidOperationException("One of the two programs is too old to open a level without building it. Use compare, which measures the opening too.");

        using KeptScripts? scripts = onlyOpening ? null : KeptScripts.Of(LevelRun.ReadSettings(levelPath), Console.Error);
        using ResultFile result = ResultFile.Create(resultPath, levelPath, onlyOpening ? ".open-times" : ".times");

        result.WriteLine($"Computer: {RuntimeInformation.OSDescription}, {Environment.ProcessorCount} processors, {LevelReport.Megabytes(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes):F0} MB, .NET {Environment.Version}");
        result.WriteLine($"Old: {GetVersion(oldFolder)}");
        result.WriteLine($"New: {GetVersion(newFolder)}");
        result.WriteLine($"Level: {Path.GetFileName(levelPath)}, pairs: {pairs}");

        DirectoryInfo work = Directory.CreateTempSubdirectory("level-times-");

        try
        {
            var oldReports = new List<LevelReport>();
            var newReports = new List<LevelReport>();
            byte[]? expected = null;
            bool same = true;
            string? differentFiles = null;

            for (int pair = 0; pair <= pairs; pair++)
            {
                // The side that runs first changes with each pair.
                foreach (bool isNew in pair % 2 == 0 ? [false, true] : (bool[])[true, false])
                {
                    string? output = onlyOpening ? null : Path.Combine(work.FullName, "level.out");
                    cancelToken.ThrowIfCancellationRequested();
                    LevelReport report = Run(isNew ? newFolder : oldFolder, levelPath, output, Path.Combine(work.FullName, "report.txt"), cancelToken);
                    byte[] file = output is null ? [] : FileWithoutMachine(output);

                    expected ??= file;

                    if (!file.AsSpan().SequenceEqual(expected))
                    {
                        same = false;
                        differentFiles ??= KeepFiles(expected, file, isNew);
                    }

                    string number = pair == 0 ? "warm-up" : $"pair {pair}";
                    Console.Error.WriteLine($"{number}, {(isNew ? "new" : "old")}: {report.Steps.Sum(step => step.Cost.Seconds):F1} s");

                    if (pair > 0)
                        (isNew ? newReports : oldReports).Add(report);
                }
            }

            string[] expectedMessages = MessagesOf(oldReports[0]);
            string[]? otherMessages = oldReports.Concat(newReports).Select(MessagesOf).FirstOrDefault(messages => !messages.SequenceEqual(expectedMessages));

            same &= otherMessages is null;

            Print(result, oldReports, newReports);
            result.WriteLine($"{(onlyOpening ? "Messages" : $"Level file: {expected?.Length} bytes. Files and messages")} of all runs: {(same ? "the same" : "DIFFERENT")}.");

            if (differentFiles is not null)
                result.WriteLine($"Two level files that differ are in {differentFiles}.");

            if (otherMessages is not null)
                PrintDifference(result, expectedMessages, otherMessages);

            result.Keep();
            Console.WriteLine($"The result is in {result.Path}.");

            return same;
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    private static LevelReport Run(string folder, string levelPath, string? output, string reportPath, CancellationToken cancelToken)
    {
        using Process process = Start(folder, output is null ? ["open", levelPath, reportPath] : ["run", levelPath, output, reportPath], showErrors: true);

        // There may be little time to clean up, and the program has nothing of its own to put back.
        using (cancelToken.Register(() => End(process)))
        {
            process.StandardOutput.ReadToEnd();
            process.WaitForExit();
        }

        cancelToken.ThrowIfCancellationRequested();

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"The program in {folder} ended with {process.ExitCode}.");

        return LevelReport.Read(reportPath);
    }

    private static void End(Process process)
    {
        try
        {
            process.Kill();
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
        {
            // It ends by itself in this moment. An error here would end this program before it has cleaned up.
        }
    }

    // The first run is one of the old program.
    private static string KeepFiles(byte[] expected, byte[] other, bool isNew)
    {
        string folder = Directory.CreateTempSubdirectory("level-times-different-").FullName;

        File.WriteAllBytes(Path.Combine(folder, "old.out"), expected);
        File.WriteAllBytes(Path.Combine(folder, isNew ? "new.out" : "old-again.out"), other);
        return folder;
    }

    // The usage that the program prints without arguments names its commands.
    private static bool CanOpen(string folder)
    {
        using Process process = Start(folder, [], showErrors: false);
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        string usage = process.StandardError.ReadToEnd();

        output.Wait();
        process.WaitForExit();

        return usage.Contains("LevelTimes open", StringComparison.Ordinal);
    }

    private static Process Start(string folder, string[] arguments, bool showErrors)
    {
        string program = GetProgram(folder);
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = !showErrors };

        start.Environment[LevelRun.ScriptsAreKeptVariable] = "1";
        start.ArgumentList.Add(program);

        foreach (string argument in arguments)
            start.ArgumentList.Add(argument);

        return Process.Start(start) ?? throw new InvalidOperationException("The program did not start.");
    }

    // The version names the commit when the program was built in a clone of the repository.
    private static string GetVersion(string folder)
        => FileVersionInfo.GetVersionInfo(GetProgram(folder)).ProductVersion ?? "unknown";

    private static string GetProgram(string folder)
    {
        string program = Path.Combine(folder, "LevelTimes.dll");
        return File.Exists(program) ? program : throw new InvalidOperationException($"There is no {program}.");
    }

    private static string[] MessagesOf(LevelReport report)
        => [.. report.Messages.Where(message => message != StepNames.Waiting)];

    private static void PrintDifference(ResultFile result, string[] expected, string[] messages)
    {
        int first = 0;

        while (first < expected.Length && first < messages.Length && expected[first] == messages[first])
            first++;

        result.WriteLine($"The first message that differs, in an old run: {expected.ElementAtOrDefault(first) ?? "none"}");
        result.WriteLine($"In another run: {messages.ElementAtOrDefault(first) ?? "none"}");
    }

    private static byte[] FileWithoutMachine(string path)
    {
        byte[] file = File.ReadAllBytes(path);

        if (file.AsSpan().StartsWith(s_tombEngineMark))
            file.AsSpan(s_machineNumber).Clear();

        return file;
    }

    private static void Print(ResultFile result, List<LevelReport> oldReports, List<LevelReport> newReports)
    {
        result.WriteLine($"{"Median",-36}{"Seconds",19}{"Processor",19}{"Allocated MB",19}");
        result.WriteLine($"{string.Empty,-36}{"old",10}{"new",9}{"old",10}{"new",9}{"old",10}{"new",9}");

        foreach (string step in oldReports[0].Steps.Concat(newReports[0].Steps).Select(step => step.Name).Distinct())
            PrintLine(step, report => report.Steps.Where(other => other.Name == step));

        foreach (string phase in oldReports[0].Steps.Select(step => LevelReport.PhaseOf(step.Name)).Distinct())
            PrintLine(phase + ", all", report => report.Steps.Where(step => LevelReport.PhaseOf(step.Name) == phase));

        foreach ((string phase, _) in oldReports[0].Peaks)
        {
            double Peak(List<LevelReport> reports) => LevelReport.Megabytes(Median(reports, report => report.Peaks.First(peak => peak.Phase == phase).Bytes));

            result.WriteLine($"Peak memory after {phase}, MB: {Peak(oldReports):F0} old, {Peak(newReports):F0} new");
        }

        void PrintLine(string name, Func<LevelReport, IEnumerable<(string Name, StepCost Cost)>> steps)
        {
            string Both(string format, Func<StepCost, double> value)
                => Side(oldReports, format, value).PadLeft(10) + Side(newReports, format, value).PadLeft(9);

            string Side(List<LevelReport> reports, string format, Func<StepCost, double> value)
                => Median(reports, report => steps(report).Sum(step => value(step.Cost))).ToString(format);

            result.WriteLine($"{name,-36}{Both("F3", cost => cost.Seconds)}{Both("F3", cost => cost.ProcessorSeconds)}{Both("F1", cost => LevelReport.Megabytes(cost.AllocatedBytes))}");
        }
    }

    private static double Median(List<LevelReport> reports, Func<LevelReport, double> value)
    {
        double[] values = [.. reports.Select(value).Order()];
        int middle = values.Length / 2;

        return values.Length % 2 == 1 ? values[middle] : (values[middle - 1] + values[middle]) / 2.0;
    }
}
