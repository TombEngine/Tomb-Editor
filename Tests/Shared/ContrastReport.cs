using System.Globalization;
using System.IO;
using System.Text;

namespace TestSupport;

/// <summary>
/// The contrast report of the theme tests (plan, section 3.6.5, decision O3): contrast standards are a suggestion, never a blocker. Every
/// measured pair is recorded with its ratio and its target, a pair below its target is logged as a warning, and nothing fails on a ratio. At the
/// end of a test run each test assembly writes its pairs next to the others in <c>artifacts/contrast-report/</c>, and the merged table is
/// <c>artifacts/contrast-report.md</c>.
/// </summary>
/// <remarks>
/// This file is linked into every test project that measures a contrast, so that the helper is one piece of code. What stays a hard
/// failure is defect detection (a phantom key, a null brush, a text token equal to its background), which compares values and not ratios.
/// </remarks>
internal static class ContrastReport
{
    /// <summary>The contrast that body text should reach: 4.5:1.</summary>
    public const double BodyText = 4.5;

    /// <summary>The contrast that muted text and non-text indicators should reach: 3:1.</summary>
    public const double Secondary = 3.0;

    /// <summary>The contrast that text on Black should reach: 7:1.</summary>
    public const double OnBlack = 7.0;

    private static readonly object s_gate = new();
    private static readonly Dictionary<string, Entry> s_entries = new(StringComparer.Ordinal);

    /// <summary>Records a measured pair, and logs a warning when it is below its target. It never fails a test.</summary>
    /// <param name="source">The test or area that measured it, such as <c>ThemeBridgeCoverage</c>.</param>
    /// <param name="pair">The name of the pair, such as <c>QuickPick selected row</c>.</param>
    /// <param name="theme">The theme or palette, or a combination such as <c>Light + tokyo-night</c>.</param>
    /// <param name="detail">What was measured, such as the two colours.</param>
    /// <param name="ratio">The WCAG contrast ratio.</param>
    /// <param name="target">The guidance target, <see cref="BodyText"/>, <see cref="Secondary"/> or <see cref="OnBlack"/>.</param>
    public static void Record(string source, string pair, string theme, string detail, double ratio, double target)
    {
        var entry = new Entry(Clean(source), Clean(pair), Clean(theme), Clean(detail), ratio, target);

        lock (s_gate)
            s_entries[$"{entry.Source}\t{entry.Pair}\t{entry.Theme}"] = entry;

        if (ratio < target)
            Console.Error.WriteLine($"warning: contrast {ratio:0.00}:1 is below {target:0.0}:1 for {entry.Source}: {entry.Pair} on {entry.Theme} ({entry.Detail}). Advisory only.");
    }

    /// <summary>Writes the pairs of this test assembly and rebuilds the merged report. Called once at the end of the run.</summary>
    public static void Flush()
    {
        Entry[] entries;

        lock (s_gate)
            entries = [.. s_entries.Values];

        if (entries.Length == 0)
            return;

        string? root = FindRoot();

        if (root is null)
            return;

        string folder = Path.Combine(root, "artifacts", "contrast-report");
        string assembly = typeof(ContrastReport).Assembly.GetName().Name ?? "tests";

        // Several test assemblies can finish at the same time in an IDE, so the merge is serialized across processes.
        using var mutex = new Mutex(false, "Global\\TombEditorContrastReport");
        bool owned = false;

        try
        {
            try
            {
                owned = mutex.WaitOne(TimeSpan.FromSeconds(30));
            }
            catch (AbandonedMutexException)
            {
                owned = true;
            }

            Directory.CreateDirectory(folder);
            File.WriteAllLines(Path.Combine(folder, assembly + ".tsv"), entries.Select(static entry => entry.ToLine()), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(root, "artifacts", "contrast-report.md"), RenderMerged(folder), new UTF8Encoding(false));
        }
        finally
        {
            if (owned)
                mutex.ReleaseMutex();
        }
    }

    private static string RenderMerged(string folder)
    {
        var all = new List<(string Assembly, Entry Entry)>();

        foreach (string file in Directory.GetFiles(folder, "*.tsv").Order(StringComparer.Ordinal))
        {
            foreach (string line in File.ReadAllLines(file))
            {
                if (Entry.TryParse(line, out Entry entry))
                    all.Add((Path.GetFileNameWithoutExtension(file), entry));
            }
        }

        var text = new StringBuilder();

        text.AppendLine("# Contrast report");
        text.AppendLine();
        text.AppendLine("Advisory only (decision O3): no test fails on a ratio. Targets are 4.5:1 for body text, 3:1 for muted text and indicators, and 7:1 for text on Black.");
        text.AppendLine();

        int below = all.Count(static item => item.Entry.Ratio < item.Entry.Target);

        text.AppendLine($"{all.Count} pairs measured by {all.Select(static item => item.Assembly).Distinct().Count()} test assemblies, {below} below their target.");
        text.AppendLine();

        if (below > 0)
        {
            text.AppendLine("## Below the target");
            text.AppendLine();
            AppendTable(text, all.Where(static item => item.Entry.Ratio < item.Entry.Target).OrderBy(static item => item.Entry.Ratio));
        }

        text.AppendLine("## All pairs");
        text.AppendLine();
        AppendTable(text, all.OrderBy(static item => item.Entry.Source, StringComparer.Ordinal).ThenBy(static item => item.Entry.Pair, StringComparer.Ordinal).ThenBy(static item => item.Entry.Theme, StringComparer.Ordinal));

        return text.ToString();
    }

    private static void AppendTable(StringBuilder text, IEnumerable<(string Assembly, Entry Entry)> rows)
    {
        text.AppendLine("| Source | Pair | Theme | Measured | Ratio | Target | Result |");
        text.AppendLine("|---|---|---|---|---|---|---|");

        foreach ((string _, Entry entry) in rows)
        {
            string ratio = entry.Ratio.ToString("0.00", CultureInfo.InvariantCulture);
            string target = entry.Target.ToString("0.0", CultureInfo.InvariantCulture);

            text.AppendLine($"| {entry.Source} | {entry.Pair} | {entry.Theme} | {entry.Detail} | {ratio}:1 | {target}:1 | {(entry.Ratio < entry.Target ? "below" : "ok")} |");
        }

        text.AppendLine();
    }

    private static string? FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Tomb Editor.sln")))
                return directory.FullName;

            directory = directory.Parent;
        }

        return null;
    }

    private static string Clean(string text)
        => text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Replace('|', '/');

    private sealed record Entry(string Source, string Pair, string Theme, string Detail, double Ratio, double Target)
    {
        public string ToLine()
            => string.Join('\t', Source, Pair, Theme, Detail, Ratio.ToString("R", CultureInfo.InvariantCulture), Target.ToString("R", CultureInfo.InvariantCulture));

        public static bool TryParse(string line, out Entry entry)
        {
            string[] parts = line.Split('\t');

            if (parts.Length == 6
                && double.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out double ratio)
                && double.TryParse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture, out double target))
            {
                entry = new Entry(parts[0], parts[1], parts[2], parts[3], ratio, target);

                return true;
            }

            entry = null!;

            return false;
        }
    }
}

/// <summary>Writes the contrast report when the test run of the assembly ends.</summary>
[Microsoft.VisualStudio.TestTools.UnitTesting.TestClass]
public sealed class ContrastReportFlush
{
    [Microsoft.VisualStudio.TestTools.UnitTesting.AssemblyCleanup]
    public static void Flush()
        => ContrastReport.Flush();
}
