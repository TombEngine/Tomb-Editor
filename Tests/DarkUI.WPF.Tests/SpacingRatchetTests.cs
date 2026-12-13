using System.IO;
using System.Text;
using System.Text.Json;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The spacing ratchet (R11): siblings are spaced by a spaced panel (<c>SpacedStackPanel.Spacing</c>, <c>SpacedGrid.RowSpacing</c> and <c>ColumnSpacing</c>), not by one-sided
/// margins on the children. <c>Goldens/spacing-ratchet.json</c> holds, for each XAML file, how many one-sided sibling margins it still has (the heuristic is in
/// <see cref="SpacingScan"/>). A count that goes up fails, a file that is not in the baseline has none, and a count that goes down passes and says how to lower the baseline.
/// </summary>
/// <remarks>
/// <para>
/// <c>SPACING_RATCHET_UPDATE=1</c> lowers the baseline to what the tree has (it never raises a count and never adds a file), and <c>SPACING_RATCHET_UPDATE=reset</c> writes the
/// counts of the tree as they are, for the first baseline and for a reviewed exception. Every run writes <c>artifacts/spacing-ratchet.txt</c>: the findings of every file with their
/// lines, which is what a lane works from.
/// </para>
/// </remarks>
[TestClass]
public class SpacingRatchetTests
{
    private const string UpdateVariable = "SPACING_RATCHET_UPDATE";

    private static readonly JsonSerializerOptions s_write = new() { WriteIndented = true };

    private static string BaselinePath => Path.Combine(RepoPaths.Goldens, "spacing-ratchet.json");

    private static string ReportPath => Path.Combine(RepoPaths.Artifacts, "spacing-ratchet.txt");

    [TestMethod]
    public void NoXamlFileHasMoreOneSidedSiblingMarginsThanItsBaseline()
    {
        SortedDictionary<string, List<SpacingFinding>> current = SpacingScan.ScanProduct();
        SortedDictionary<string, int> baseline = ReadBaseline();
        string update = Environment.GetEnvironmentVariable(UpdateVariable) ?? string.Empty;

        WriteReport(current);

        if (update == "reset")
        {
            WriteBaseline(current.ToDictionary(static pair => pair.Key, static pair => pair.Value.Count, StringComparer.Ordinal));
            baseline = ReadBaseline();
        }

        var failures = new List<string>();

        foreach ((string file, List<SpacingFinding> findings) in current)
        {
            baseline.TryGetValue(file, out int allowed);

            if (findings.Count > allowed)
            {
                failures.Add(
                    $"{file} has {findings.Count} one-sided sibling margins and the baseline allows {allowed}"
                    + (allowed == 0 && !baseline.ContainsKey(file) ? " (the file is not in the baseline)" : string.Empty)
                    + ": " + string.Join("; ", findings.Select(static finding => $"line {finding.Line} {finding.Element} Margin={finding.Margin} in {finding.Parent}")));
            }
        }

        var lowered = baseline
            .Select(pair => (File: pair.Key, Allowed: pair.Value, Now: current.TryGetValue(pair.Key, out List<SpacingFinding>? findings) ? findings.Count : 0))
            .Where(static entry => entry.Now < entry.Allowed)
            .ToList();

        if (lowered.Count > 0 && update == "1" && failures.Count == 0)
        {
            WriteBaseline(baseline.ToDictionary(static pair => pair.Key, pair => current.TryGetValue(pair.Key, out List<SpacingFinding>? findings) ? Math.Min(pair.Value, findings.Count) : 0, StringComparer.Ordinal));
            Console.WriteLine($"Spacing ratchet: the baseline was lowered for {lowered.Count} files; review and commit {RepoPaths.Relative(BaselinePath)}.");
        }
        else if (lowered.Count > 0)
        {
            Console.WriteLine(
                $"Spacing ratchet: {lowered.Count} files have fewer one-sided sibling margins than the baseline ({lowered.Sum(static entry => entry.Allowed)} to {lowered.Sum(static entry => entry.Now)}). "
                + $"Lower the baseline: set {UpdateVariable}=1, run this test again ('dotnet test Tests/DarkUI.WPF.Tests -p:Platform=x64 --filter ClassName~SpacingRatchetTests'), "
                + $"and commit {RepoPaths.Relative(BaselinePath)}. Files: {string.Join(", ", lowered.Select(static entry => $"{entry.File} {entry.Allowed}->{entry.Now}"))}");
        }

        Assert.AreEqual(
            0,
            failures.Count,
            "Spacing ratchet: a count went up. Space siblings with the Spacing, RowSpacing or ColumnSpacing of a spaced panel instead of a margin on the child; a margin that is not spacing "
            + $"(an inset, an indent, an overlap that is the design) stays and gets a '<!-- {SpacingScan.OptOut}: why -->' comment before the element. The full list is in {RepoPaths.Relative(ReportPath)}."
            + Environment.NewLine + string.Join(Environment.NewLine, failures));
    }

    [TestMethod]
    public void TheBaselineHasNoZeroCountsAndItsTotalIsTheSumOfItsFiles()
    {
        // A hand edit that leaves a zero behind, or a total that is out of date, is noise in the next review.
        SortedDictionary<string, int> baseline = ReadBaseline();
        string[] zero = [.. baseline.Where(static pair => pair.Value <= 0).Select(static pair => pair.Key)];

        Assert.AreEqual(0, zero.Length, "The baseline has a count of zero for: " + string.Join(", ", zero) + $". Set {UpdateVariable}=1 and run the ratchet test to drop them.");

        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(BaselinePath));

        Assert.AreEqual(baseline.Values.Sum(), document.RootElement.GetProperty("Total").GetInt32(), $"The Total of {RepoPaths.Relative(BaselinePath)} is not the sum of its files.");
    }

    private static SortedDictionary<string, int> ReadBaseline()
    {
        var baseline = new SortedDictionary<string, int>(StringComparer.Ordinal);

        if (!File.Exists(BaselinePath))
            return baseline;

        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(BaselinePath));

        if (document.RootElement.TryGetProperty("Files", out JsonElement files))
        {
            foreach (JsonProperty file in files.EnumerateObject())
                baseline[file.Name] = file.Value.GetInt32();
        }

        return baseline;
    }

    private static void WriteBaseline(IReadOnlyDictionary<string, int> files)
    {
        var sorted = new SortedDictionary<string, int>(files.Where(static pair => pair.Value > 0).ToDictionary(static pair => pair.Key, static pair => pair.Value), StringComparer.Ordinal);

        // Written by hand so that the heuristic and the total come before the files.
        string json = "{\n"
            + "  \"Heuristic\": \"One-sided sibling margins per XAML file: see Tests/DarkUI.WPF.Tests/Infrastructure/SpacingScan.cs. A count never goes up.\",\n"
            + $"  \"Total\": {sorted.Values.Sum()},\n"
            + "  \"Files\": " + JsonSerializer.Serialize(sorted, s_write).Replace("\r\n", "\n").Replace("\n", "\n  ") + "\n"
            + "}\n";

        RepoPaths.CreateDirectoryFor(BaselinePath);
        File.WriteAllText(BaselinePath, json.Replace("\n", "\r\n"), new UTF8Encoding(false));
    }

    private static void WriteReport(SortedDictionary<string, List<SpacingFinding>> current)
    {
        var text = new StringBuilder();

        text.Append("One-sided sibling margins, by file (").Append(current.Values.Sum(static findings => findings.Count)).Append(" in ").Append(current.Count).AppendLine(" files).");

        foreach ((string file, List<SpacingFinding> findings) in current)
        {
            text.Append(file).Append(": ").Append(findings.Count).AppendLine();

            foreach (SpacingFinding finding in findings)
                text.Append("  line ").Append(finding.Line).Append(' ').Append(finding.Element).Append(" Margin=").Append(finding.Margin).Append(" in ").AppendLine(finding.Parent);
        }

        RepoPaths.CreateDirectoryFor(ReportPath);
        File.WriteAllText(ReportPath, text.ToString(), new UTF8Encoding(false));
    }
}
