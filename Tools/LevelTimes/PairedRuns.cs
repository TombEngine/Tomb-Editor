using System.Diagnostics;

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
    /// <param name="onlyOpening">Whether the level is only opened and not built, so that there is no level file to compare.</param>
    /// <returns><see langword="true"/> when every level file and every list of messages is the same.</returns>
    public static bool Compare(string oldFolder, string newFolder, string levelPath, int pairs, bool onlyOpening)
    {
        DirectoryInfo work = Directory.CreateTempSubdirectory("level-times-");

        try
        {
            var oldReports = new List<LevelReport>();
            var newReports = new List<LevelReport>();
            byte[]? expected = null;
            bool same = true;

            for (int pair = 0; pair <= pairs; pair++)
            {
                // The side that runs first changes with each pair.
                foreach (bool isNew in pair % 2 == 0 ? [false, true] : (bool[])[true, false])
                {
                    string? output = onlyOpening ? null : Path.Combine(work.FullName, "level.out");
                    LevelReport report = Run(isNew ? newFolder : oldFolder, levelPath, output, Path.Combine(work.FullName, "report.txt"));
                    byte[] file = output is null ? [] : FileWithoutMachine(output);

                    expected ??= file;
                    same &= file.AsSpan().SequenceEqual(expected);

                    if (pair > 0)
                        (isNew ? newReports : oldReports).Add(report);
                }
            }

            same &= oldReports.Concat(newReports).All(report => report.Messages.SequenceEqual(oldReports[0].Messages));

            Print(oldReports, newReports);
            Console.WriteLine($"{(onlyOpening ? "Messages" : $"Level file: {expected?.Length} bytes. Files and messages")} of all runs: {(same ? "the same" : "DIFFERENT")}.");
            return same;
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    private static LevelReport Run(string folder, string levelPath, string? output, string reportPath)
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true };

        foreach (string argument in (string[])[Path.Combine(folder, "LevelTimes.dll"), .. output is null ? (string[])["open", levelPath, reportPath] : ["run", levelPath, output, reportPath]])
            start.ArgumentList.Add(argument);

        using Process process = Process.Start(start) ?? throw new InvalidOperationException("The program did not start.");
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"The program in {folder} ended with {process.ExitCode}.");

        return LevelReport.Read(reportPath);
    }

    private static byte[] FileWithoutMachine(string path)
    {
        byte[] file = File.ReadAllBytes(path);

        if (file.AsSpan().StartsWith(s_tombEngineMark))
            file.AsSpan(s_machineNumber).Clear();

        return file;
    }

    private static void Print(List<LevelReport> oldReports, List<LevelReport> newReports)
    {
        Console.WriteLine($"{"Median",-36}{"Seconds",19}{"Processor",19}{"Allocated MB",19}");
        Console.WriteLine($"{string.Empty,-36}{"old",10}{"new",9}{"old",10}{"new",9}{"old",10}{"new",9}");

        foreach (string step in oldReports[0].Steps.Concat(newReports[0].Steps).Select(step => step.Name).Distinct())
            PrintLine(step, report => report.Steps.Where(other => other.Name == step));

        foreach (string phase in oldReports[0].Steps.Select(step => LevelReport.PhaseOf(step.Name)).Distinct())
            PrintLine(phase + ", all", report => report.Steps.Where(step => LevelReport.PhaseOf(step.Name) == phase));

        foreach ((string phase, _) in oldReports[0].Peaks)
        {
            double Peak(List<LevelReport> reports) => LevelReport.Megabytes(Median(reports, report => report.Peaks.First(peak => peak.Phase == phase).Bytes));

            Console.WriteLine($"Peak memory after {phase}, MB: {Peak(oldReports):F0} old, {Peak(newReports):F0} new");
        }

        void PrintLine(string name, Func<LevelReport, IEnumerable<(string Name, StepCost Cost)>> steps)
        {
            string Both(string format, Func<StepCost, double> value)
                => Side(oldReports, format, value).PadLeft(10) + Side(newReports, format, value).PadLeft(9);

            string Side(List<LevelReport> reports, string format, Func<StepCost, double> value)
                => Median(reports, report => steps(report).Sum(step => value(step.Cost))).ToString(format);

            Console.WriteLine($"{name,-36}{Both("F3", cost => cost.Seconds)}{Both("F3", cost => cost.ProcessorSeconds)}{Both("F1", cost => LevelReport.Megabytes(cost.AllocatedBytes))}");
        }
    }

    private static double Median(List<LevelReport> reports, Func<LevelReport, double> value)
    {
        double[] values = [.. reports.Select(value).Order()];
        int middle = values.Length / 2;

        return values.Length % 2 == 1 ? values[middle] : (values[middle - 1] + values[middle]) / 2.0;
    }
}
