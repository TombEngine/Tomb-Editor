using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The host C# code takes its colours from the tokens too: a <c>Color.FromRgb</c>, <c>Color.FromArgb</c>, <c>Colors.X</c>, <c>Brushes.X</c> or hex string
/// in a file that draws with WPF colours is a colour that no theme can change (R8 plan, section 2.2). The XAML literals have their own ratchet
/// (<c>HostChromeLiteralTests</c>). A file may read colours only when <c>Goldens/host-allowlists.json</c> names it with the reason: a domain palette
/// (a map, a texture, a swatch: the data decides, not the theme) or a chrome colour that waits for its token. A read in another file fails with
/// its line, and an entry whose file has no reads any more is stale and fails.
/// </summary>
[TestClass]
public class HostCSharpColourTests
{
    [TestMethod]
    public void TheColourReadsOfTheHostCode_AreInTheFilesOfTheAllowList()
    {
        var problems = Check(HostScans.CSharpColourReads(), HostAllowList.CSharpColourFiles());

        Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void TheEntries_HaveAReasonAndAreUnique()
    {
        var entries = HostAllowList.CSharpColourFiles();

        Assert.IsTrue(entries.All(static entry => entry.Reason.Trim().Length >= 10), "Every entry names why the file may read colours.");
        Assert.AreEqual(entries.Count, entries.Select(static entry => entry.File).Distinct(StringComparer.Ordinal).Count(), "A file has one entry.");
    }

    [TestMethod]
    public void TheCheck_FailsWithFileAndLineForANewReadAndForAStaleEntry()
    {
        var reads = new List<HostScans.CSharpColourRead>
        {
            new("TE", "A.cs", 12, "Colors.Red"),
            new("TE", "A.cs", 30, "Colors.Blue"),
            new("TE", "B.cs", 7, "Brushes.White")
        };
        var entries = new List<HostAllowList.CSharpColourEntry> { new("A.cs", "a map palette"), new("C.cs", "a swatch palette") };

        var problems = Check(reads, entries);

        Assert.AreEqual(2, problems.Count);
        Assert.IsTrue(problems.Any(static problem => problem.StartsWith("B.cs(7)", StringComparison.Ordinal) && problem.Contains("Brushes.White", StringComparison.Ordinal)), "the new read with file and line");
        Assert.IsTrue(problems.Any(static problem => problem.Contains("C.cs", StringComparison.Ordinal) && problem.Contains("stale", StringComparison.Ordinal)), "the stale entry");
        Assert.AreEqual(0, Check([new("TE", "A.cs", 12, "Colors.Red")], [new("A.cs", "a map palette")]).Count, "a listed file may read any number of colours");
    }

    private static List<string> Check(IReadOnlyList<HostScans.CSharpColourRead> reads, IReadOnlyList<HostAllowList.CSharpColourEntry> entries)
    {
        var allowed = entries.Select(static entry => entry.File).ToHashSet(StringComparer.Ordinal);
        var problems = new List<string>();

        foreach (HostScans.CSharpColourRead read in reads.Where(read => !allowed.Contains(read.File)).OrderBy(static read => read.File, StringComparer.Ordinal).ThenBy(static read => read.Line))
        {
            problems.Add($"{read.File}({read.Line}): {read.Text} is a colour that no theme can change. Read a Brush_ or Color_ token (ThemeTokens, or the DynamicResource of the view); "
                + "a domain palette or a colour that waits for its token is entered in host-allowlists.json with its reason.");
        }

        var files = reads.Select(static read => read.File).ToHashSet(StringComparer.Ordinal);

        foreach (HostAllowList.CSharpColourEntry entry in entries.Where(entry => !files.Contains(entry.File)))
            problems.Add($"{entry.File}: the allow-list entry is stale, the file has no colour reads any more. Remove the entry from host-allowlists.json.");

        return problems;
    }
}
