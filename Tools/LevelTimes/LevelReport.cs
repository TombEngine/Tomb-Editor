using System.Globalization;

namespace LevelTimes;

/// <summary>What one process measured: the steps, the peak of its memory after each phase, and the messages of the build.</summary>
internal sealed class LevelReport
{
    private const string StepLine = "step";
    private const string PeakLine = "peak";
    private const string MessageLine = "message";

    /// <summary>Gets the steps with their costs. The name of a step starts with its phase, <c>Open</c> or <c>Build</c>.</summary>
    public List<(string Name, StepCost Cost)> Steps { get; } = [];

    /// <summary>Gets the largest memory of the process until the end of each phase, in bytes.</summary>
    public List<(string Phase, long Bytes)> Peaks { get; } = [];

    /// <summary>Gets the messages and the warnings of the build, in their order.</summary>
    public List<string> Messages { get; } = [];

    /// <summary>Writes the report as lines of fields between tabs, for <see cref="Read"/>.</summary>
    public void Write(string path)
    {
        var lines = new List<string>();

        foreach ((string name, StepCost cost) in Steps)
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"{StepLine}\t{name}\t{cost.Seconds:R}\t{cost.ProcessorSeconds:R}\t{cost.AllocatedBytes}"));

        foreach ((string phase, long bytes) in Peaks)
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"{PeakLine}\t{phase}\t{bytes}"));

        foreach (string message in Messages)
            lines.Add($"{MessageLine}\t{message.ReplaceLineEndings(" | ")}");

        File.WriteAllLines(path, lines);
    }

    /// <summary>Reads a report that <see cref="Write"/> wrote.</summary>
    public static LevelReport Read(string path)
    {
        var report = new LevelReport();

        foreach (string line in File.ReadLines(path))
        {
            string[] fields = line.Split('\t');

            switch (fields[0])
            {
                case StepLine:
                    report.Steps.Add((fields[1], new StepCost(Number(fields[2]), Number(fields[3]), long.Parse(fields[4], CultureInfo.InvariantCulture))));
                    break;

                case PeakLine:
                    report.Peaks.Add((fields[1], long.Parse(fields[2], CultureInfo.InvariantCulture)));
                    break;

                default:
                    report.Messages.Add(line[(MessageLine.Length + 1)..]);
                    break;
            }
        }

        return report;
    }

    /// <summary>Prints the steps with a sum for each phase, and the peaks.</summary>
    public void Print(TextWriter output)
    {
        output.WriteLine($"{"Step",-36}{"Seconds",10}{"Processor",11}{"Allocated MB",14}");

        foreach (IGrouping<string, (string Name, StepCost Cost)> phase in Steps.GroupBy(step => PhaseOf(step.Name)))
        {
            StepCost sum = default;

            foreach ((string name, StepCost cost) in phase)
            {
                PrintCost(output, name, cost);
                sum += cost;
            }

            PrintCost(output, phase.Key + ", all", sum);
        }

        foreach ((string name, long bytes) in Peaks)
            output.WriteLine($"Peak memory after {name}: {Megabytes(bytes):F0} MB");
    }

    /// <summary>Gets the phase that the name of a step starts with.</summary>
    public static string PhaseOf(string step) => step[..step.IndexOf(':', StringComparison.Ordinal)];

    /// <summary>Gets a number of bytes in megabytes.</summary>
    public static double Megabytes(double bytes) => bytes / (1024.0 * 1024.0);

    private static void PrintCost(TextWriter output, string name, StepCost cost)
        => output.WriteLine($"{name,-36}{cost.Seconds,10:F3}{cost.ProcessorSeconds,11:F3}{Megabytes(cost.AllocatedBytes),14:F1}");

    private static double Number(string text) => double.Parse(text, CultureInfo.InvariantCulture);
}
