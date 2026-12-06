using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// Host XAML takes its colours from the tokens, not from hex and named colour literals (R8 plan, section 2.2). The ceiling of each project is the
/// number of literals today, without the literals that <c>Goldens/host-allowlists.json</c> names by file and value, which are domain colours (a picture
/// decides, not the theme); an entry that matches fewer literals than it says is stale and fails.
/// </summary>
[TestClass]
public class HostChromeLiteralTests
{
    [TestMethod]
    public void TheColourLiteralsOfTheHosts_StayWithinTheCeilingOfEachProject()
    {
        var allowed = HostAllowList.Literals();
        var table = HostProjects.NewTable();
        var used = new Dictionary<HostAllowList.LiteralEntry, int>();

        foreach (HostScans.ColourLiteral literal in HostScans.ColourLiterals())
        {
            var entry = allowed.FirstOrDefault(entry => Covers(entry, literal) && used.GetValueOrDefault(entry) < entry.Count);

            if (entry is not null)
            {
                used[entry] = used.GetValueOrDefault(entry) + 1;

                continue;
            }

            table[literal.Project][literal.File] = table[literal.Project].GetValueOrDefault(literal.File) + 1;
        }

        var stale = allowed.Where(entry => used.GetValueOrDefault(entry) != entry.Count)
            .Select(entry => $"{entry.File} {entry.Value} {entry.Element}: {used.GetValueOrDefault(entry)} of {entry.Count}")
            .ToArray();

        Assert.AreEqual(0, stale.Length, "These allow-list entries match fewer colour literals than they say: " + string.Join(", ", stale));

        HostRatchets.Check("HostChromeLiteral", table, "Read a Brush_ token (or a Metric) instead of the literal; a domain colour is entered in host-allowlists.json with its reason.");
    }

    [TestMethod]
    public void AnEntry_CoversALiteralByFileValueAndElement_NotByLine()
    {
        var entry = new HostAllowList.LiteralEntry("A.xaml", "#CC000000", "Border", 2, "reason");

        Assert.IsTrue(Covers(entry, new HostScans.ColourLiteral("TE", "A.xaml", 10, "#cc000000", "Border")), "the same literal, whatever the line and the case");
        Assert.IsTrue(Covers(entry, new HostScans.ColourLiteral("TE", "A.xaml", 900, "#CC000000", "Border")), "a merge that moves the line");
        Assert.IsFalse(Covers(entry, new HostScans.ColourLiteral("TE", "A.xaml", 10, "#CC000001", "Border")), "another value");
        Assert.IsFalse(Covers(entry, new HostScans.ColourLiteral("TE", "A.xaml", 10, "#CC000000", "TextBlock")), "another element");
        Assert.IsFalse(Covers(entry, new HostScans.ColourLiteral("TE", "B.xaml", 10, "#CC000000", "Border")), "another file");
        Assert.IsTrue(Covers(entry with { Element = null }, new HostScans.ColourLiteral("TE", "A.xaml", 10, "#CC000000", "TextBlock")), "no element means any");
    }

    private static bool Covers(HostAllowList.LiteralEntry entry, HostScans.ColourLiteral literal)
        => string.Equals(entry.File, literal.File, StringComparison.Ordinal)
            && string.Equals(entry.Value, literal.Value, StringComparison.OrdinalIgnoreCase)
            && (entry.Element is null || string.Equals(entry.Element, literal.Element, StringComparison.Ordinal));
}
