using System.IO;
using System.Text;
using System.Text.Json;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The spacing ratchet: siblings are spaced by a spaced panel (<c>SpacedStackPanel.Spacing</c>, <c>SpacedGrid.RowSpacing</c> and <c>ColumnSpacing</c>), not by one-sided
/// margins on the children. <c>Goldens/spacing-ratchet.json</c> holds, for each XAML file, how many one-sided sibling margins it still has (the heuristic is in
/// <see cref="SpacingScan"/>). A count that goes up fails, a file that is not in the baseline has none, and a count that goes down passes and says how to lower the baseline.
/// </summary>
/// <remarks>
/// <para>
/// <c>SPACING_RATCHET_UPDATE=1</c> lowers the baseline to what the tree has, for the margins and for the exemptions (it never raises a count and never adds a file).
/// <c>SPACING_RATCHET_UPDATE=exempt</c> does the same and also lets a file trade findings for exemptions: its exemptions may rise only by as much as its findings fall
/// (see <see cref="MayTradeExemptions"/>), so a change can mark a real inset without touching any other file. <c>SPACING_RATCHET_UPDATE=reset</c> writes the
/// counts of the tree as they are, for the first baseline and for a reviewed exception. Every run writes <c>artifacts/spacing-ratchet.txt</c>: the findings of every file with their
/// lines, which is what a migration works from.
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
    public void NoXamlFileHasMoreOneSidedSiblingMarginsOrExemptionsThanItsBaseline()
    {
        SortedDictionary<string, FileScan> current = SpacingScan.ScanProduct();
        Baseline baseline = ReadBaseline();
        string update = Environment.GetEnvironmentVariable(UpdateVariable) ?? string.Empty;

        WriteReport(current);

        if (update == "reset")
        {
            WriteBaseline(new Baseline(
                current.ToDictionary(static pair => pair.Key, static pair => pair.Value.Findings.Count, StringComparer.Ordinal),
                current.ToDictionary(static pair => pair.Key, static pair => pair.Value.Exemptions.Count, StringComparer.Ordinal)));
            baseline = ReadBaseline();
        }

        var failures = new List<string>();

        foreach ((string file, FileScan scan) in current)
        {
            baseline.Files.TryGetValue(file, out int allowed);
            baseline.Exemptions.TryGetValue(file, out int allowedExemptions);

            if (scan.Findings.Count > allowed)
            {
                failures.Add(
                    $"{file} has {scan.Findings.Count} one-sided sibling margins and the baseline allows {allowed}"
                    + (allowed == 0 && !baseline.Files.ContainsKey(file) ? " (the file is not in the baseline)" : string.Empty)
                    + ": " + string.Join("; ", scan.Findings.Select(static finding => $"line {finding.Line} {finding.Element} Margin={finding.Margin} in {finding.Parent}")));
            }

            if (scan.Exemptions.Count > allowedExemptions && !(update == "exempt" && MayTradeExemptions(allowed, allowedExemptions, scan.Findings.Count, scan.Exemptions.Count)))
            {
                failures.Add(
                    $"{file} has {scan.Exemptions.Count} margins exempted by a '{SpacingScan.OptOut}: reason' comment and the baseline allows {allowedExemptions}: "
                    + string.Join("; ", scan.Exemptions.Select(static finding => $"line {finding.Line} {finding.Element} Margin={finding.Margin}"))
                    + ". An exemption is reviewed like a margin: add it with SPACING_RATCHET_UPDATE=exempt in the commit that converts the file (its exemptions may rise only by as much as its findings fall), with the reason in the comment.");
            }
        }

        var lowered = baseline.Files
            .Select(pair => (File: pair.Key, Allowed: pair.Value, Now: current.TryGetValue(pair.Key, out FileScan? scan) ? scan.Findings.Count : 0))
            .Where(static entry => entry.Now < entry.Allowed)
            .ToList();
        var loweredExemptions = baseline.Exemptions
            .Where(pair => (current.TryGetValue(pair.Key, out FileScan? scan) ? scan.Exemptions.Count : 0) < pair.Value)
            .ToList();

        if (update == "exempt" && failures.Count == 0)
        {
            WriteBaseline(TradeBaseline(baseline, current));
            Console.WriteLine($"Spacing ratchet: the baseline was lowered and exemptions were traded for findings; review and commit {RepoPaths.Relative(BaselinePath)}.");

            return;
        }

        if ((lowered.Count > 0 || loweredExemptions.Count > 0) && update == "1" && failures.Count == 0)
        {
            WriteBaseline(new Baseline(
                baseline.Files.ToDictionary(static pair => pair.Key, pair => current.TryGetValue(pair.Key, out FileScan? scan) ? Math.Min(pair.Value, scan.Findings.Count) : 0, StringComparer.Ordinal),
                baseline.Exemptions.ToDictionary(static pair => pair.Key, pair => current.TryGetValue(pair.Key, out FileScan? scan) ? Math.Min(pair.Value, scan.Exemptions.Count) : 0, StringComparer.Ordinal)));
            Console.WriteLine($"Spacing ratchet: the baseline was lowered for {lowered.Count} files and {loweredExemptions.Count} exemption counts; review and commit {RepoPaths.Relative(BaselinePath)}.");
        }
        else if (lowered.Count > 0 || loweredExemptions.Count > 0)
        {
            Console.WriteLine(
                $"Spacing ratchet: {lowered.Count} files have fewer one-sided sibling margins than the baseline ({lowered.Sum(static entry => entry.Allowed)} to {lowered.Sum(static entry => entry.Now)}), "
                + $"and {loweredExemptions.Count} files fewer exemptions. "
                + $"Lower the baseline: set {UpdateVariable}=1, run this test again ('dotnet test Tests/DarkUI.WPF.Tests -p:Platform=x64 --filter ClassName~SpacingRatchetTests'), "
                + $"and commit {RepoPaths.Relative(BaselinePath)}. Files: {string.Join(", ", lowered.Select(static entry => $"{entry.File} {entry.Allowed}->{entry.Now}"))}");
        }

        Assert.AreEqual(
            0,
            failures.Count,
            "Spacing ratchet: a count went up. Space siblings with the Spacing, RowSpacing or ColumnSpacing of a spaced panel instead of a margin on the child; a margin that is not spacing "
            + $"(an inset, an indent, an overlap that is the design) stays and gets a '<!-- {SpacingScan.OptOut}: why -->' comment before the element, with the reason. The full list is in {RepoPaths.Relative(ReportPath)}."
            + Environment.NewLine + string.Join(Environment.NewLine, failures));
    }

    [TestMethod]
    public void TheBaselineHasNoZeroCountsAndItsTotalsAreTheSumsOfItsFiles()
    {
        // A hand edit that leaves a zero behind, or a total that is out of date, is noise in the next review.
        Baseline baseline = ReadBaseline();
        string[] zero = [.. baseline.Files.Concat(baseline.Exemptions).Where(static pair => pair.Value <= 0).Select(static pair => pair.Key)];

        Assert.AreEqual(0, zero.Length, "The baseline has a count of zero for: " + string.Join(", ", zero) + $". Set {UpdateVariable}=1 and run the ratchet test to drop them.");

        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(BaselinePath));

        Assert.AreEqual(baseline.Files.Values.Sum(), document.RootElement.GetProperty("Total").GetInt32(), $"The Total of {RepoPaths.Relative(BaselinePath)} is not the sum of its files.");
        Assert.AreEqual(baseline.Exemptions.Values.Sum(), document.RootElement.GetProperty("ExemptionsTotal").GetInt32(), $"The ExemptionsTotal of {RepoPaths.Relative(BaselinePath)} is not the sum of its files.");
    }

    [TestMethod]
    [DataRow(5, 0, 3, 2, true, DisplayName = "Two findings become two exemptions")]
    [DataRow(5, 0, 3, 1, true, DisplayName = "Fewer exemptions than the findings that went")]
    [DataRow(5, 0, 4, 2, false, DisplayName = "More exemptions than the findings that went")]
    [DataRow(5, 1, 6, 0, false, DisplayName = "A finding count never rises")]
    [DataRow(0, 0, 0, 1, false, DisplayName = "A file with no findings cannot gain an exemption")]
    [DataRow(4, 2, 2, 4, true, DisplayName = "Existing exemptions count in the trade")]
    public void AnExemptionMayOnlyReplaceAFinding(int allowed, int allowedExemptions, int findings, int exemptions, bool expected)
        => Assert.AreEqual(expected, MayTradeExemptions(allowed, allowedExemptions, findings, exemptions));

    /// <summary>
    /// Gets a value that tells whether a file's new exemption count is paid for by findings it no longer has: its findings never rise, and findings plus exemptions never rise.
    /// </summary>
    internal static bool MayTradeExemptions(int allowed, int allowedExemptions, int findings, int exemptions)
        => findings <= allowed && findings + exemptions <= allowed + allowedExemptions;

    // Every file of the baseline keeps the lower of its counts, except that a file whose exemptions rose within MayTradeExemptions takes its new exemption count.
    private static Baseline TradeBaseline(Baseline baseline, IReadOnlyDictionary<string, FileScan> current)
    {
        var files = new Dictionary<string, int>(StringComparer.Ordinal);
        var exemptions = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach ((string file, int allowed) in baseline.Files)
        {
            current.TryGetValue(file, out FileScan? scan);
            baseline.Exemptions.TryGetValue(file, out int allowedExemptions);

            int findings = scan?.Findings.Count ?? 0;
            int exempted = scan?.Exemptions.Count ?? 0;

            files[file] = Math.Min(allowed, findings);
            exemptions[file] = MayTradeExemptions(allowed, allowedExemptions, findings, exempted) ? exempted : Math.Min(allowedExemptions, exempted);
        }

        foreach ((string file, int allowedExemptions) in baseline.Exemptions)
        {
            if (!baseline.Files.ContainsKey(file))
                exemptions[file] = Math.Min(allowedExemptions, current.TryGetValue(file, out FileScan? scan) ? scan.Exemptions.Count : 0);
        }

        return new Baseline(files, exemptions);
    }

    private sealed record Baseline(IReadOnlyDictionary<string, int> Files, IReadOnlyDictionary<string, int> Exemptions);

    private static Baseline ReadBaseline()
    {
        if (!File.Exists(BaselinePath))
            return new Baseline(new Dictionary<string, int>(), new Dictionary<string, int>());

        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(BaselinePath));

        return new Baseline(ReadSection(document.RootElement, "Files"), ReadSection(document.RootElement, "Exemptions"));
    }

    private static SortedDictionary<string, int> ReadSection(JsonElement root, string name)
    {
        var section = new SortedDictionary<string, int>(StringComparer.Ordinal);

        if (root.TryGetProperty(name, out JsonElement files))
        {
            foreach (JsonProperty file in files.EnumerateObject())
                section[file.Name] = file.Value.GetInt32();
        }

        return section;
    }

    private static void WriteBaseline(Baseline baseline)
    {
        var files = new SortedDictionary<string, int>(baseline.Files.Where(static pair => pair.Value > 0).ToDictionary(static pair => pair.Key, static pair => pair.Value), StringComparer.Ordinal);
        var exemptions = new SortedDictionary<string, int>(baseline.Exemptions.Where(static pair => pair.Value > 0).ToDictionary(static pair => pair.Key, static pair => pair.Value), StringComparer.Ordinal);

        // Written by hand so that the heuristic and the totals come before the files.
        string json = "{\n"
            + "  \"Heuristic\": \"One-sided sibling margins per XAML file, and the margins that a spacing-ok comment exempts: see Tests/DarkUI.WPF.Tests/Infrastructure/SpacingScan.cs. A count never goes up.\",\n"
            + $"  \"Total\": {files.Values.Sum()},\n"
            + $"  \"ExemptionsTotal\": {exemptions.Values.Sum()},\n"
            + "  \"Files\": " + Indent(JsonSerializer.Serialize(files, s_write)) + ",\n"
            + "  \"Exemptions\": " + Indent(JsonSerializer.Serialize(exemptions, s_write)) + "\n"
            + "}\n";

        RepoPaths.CreateDirectoryFor(BaselinePath);
        File.WriteAllText(BaselinePath, json.Replace("\n", "\r\n"), new UTF8Encoding(false));
    }

    private static string Indent(string json)
        => json.Replace("\r\n", "\n").Replace("\n", "\n  ");

    private static void WriteReport(SortedDictionary<string, FileScan> current)
    {
        var text = new StringBuilder();

        text.Append("One-sided sibling margins, by file (").Append(current.Values.Sum(static scan => scan.Findings.Count)).Append(" in ").Append(current.Count(static pair => pair.Value.Findings.Count > 0))
            .Append(" files), and exemptions (").Append(current.Values.Sum(static scan => scan.Exemptions.Count)).AppendLine(").");

        foreach ((string file, FileScan scan) in current)
        {
            text.Append(file).Append(": ").Append(scan.Findings.Count).Append(" (exempt ").Append(scan.Exemptions.Count).AppendLine(")");

            foreach (SpacingFinding finding in scan.Findings)
                text.Append("  line ").Append(finding.Line).Append(' ').Append(finding.Element).Append(" Margin=").Append(finding.Margin).Append(" in ").AppendLine(finding.Parent);

            foreach (SpacingFinding finding in scan.Exemptions)
                text.Append("  exempt line ").Append(finding.Line).Append(' ').Append(finding.Element).Append(" Margin=").Append(finding.Margin).Append(" in ").AppendLine(finding.Parent);
        }

        RepoPaths.CreateDirectoryFor(ReportPath);
        File.WriteAllText(ReportPath, text.ToString(), new UTF8Encoding(false));
    }
}
