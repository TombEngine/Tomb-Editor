using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// Host XAML takes its colours from the tokens, not from hex and named colour literals (R8 plan, section 2.2). The ceiling of each project is the
/// number of literals today, without the ranges of lines in <c>Goldens/host-allowlists.json</c>, which are domain colours (a picture decides, not the
/// theme); an entry that matches no literal is stale and fails.
/// </summary>
[TestClass]
public class HostChromeLiteralTests
{
    [TestMethod]
    public void TheColourLiteralsOfTheHosts_StayWithinTheCeilingOfEachProject()
    {
        var allowed = HostAllowList.Literals();
        var table = HostProjects.NewTable();
        var used = new HashSet<HostAllowList.LiteralEntry>();

        foreach ((string project, string file, int line, _) in HostScans.ColourLiterals())
        {
            var entry = allowed.FirstOrDefault(entry => entry.File == file && line >= entry.FromLine && line <= entry.ToLine);

            if (entry is not null)
            {
                used.Add(entry);

                continue;
            }

            table[project][file] = table[project].GetValueOrDefault(file) + 1;
        }

        var stale = allowed.Where(entry => !used.Contains(entry)).Select(static entry => $"{entry.File}:{entry.FromLine}-{entry.ToLine}").ToArray();

        Assert.AreEqual(0, stale.Length, "These allow-list entries match no colour literal any more: " + string.Join(", ", stale));

        HostRatchets.Check("HostChromeLiteral", table, "Read a Brush_ token (or a Metric) instead of the literal; a domain colour is entered in host-allowlists.json with its reason.");
    }
}
