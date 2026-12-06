using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The host scans must see what they guard: a scan that finds nothing passes every ceiling. These tests pin that each scan finds a known form, that
/// every host XAML file parses, and that the files of the hosts fall into the projects of the R8 plan.
/// </summary>
[TestClass]
public class HostScanTests
{
    [TestMethod]
    public void EveryHostXamlFile_IsWellFormed()
        => CollectionAssert.AreEqual(Array.Empty<string>(), HostScans.UnparsableXaml().ToArray());

    [TestMethod]
    public void EachScan_FindsAKnownForm()
    {
        Assert.IsTrue(Total(HostScans.AliasReads()) > 0, "alias reads");
        Assert.IsTrue(Total(HostScans.OverlayPairReads()) > 0, "overlay pair reads");
        Assert.IsTrue(Total(HostScans.DefaultsReads()) > 100, "Defaults uses");
        Assert.IsTrue(Total(HostScans.ThemeIdentityReads()) > 0, "theme identity reads");
        Assert.IsTrue(Total(HostScans.OtherCornerRadii()) > 0, "other literal radii");
        Assert.IsTrue(HostScans.LocalTemplates().Count > 0, "local templates");
        Assert.IsTrue(HostScans.ColourLiterals().Count > 0, "colour literals");
    }

    [TestMethod]
    public void TheProjects_AreFoundByTheirFolder()
    {
        string?[] projects = [.. HostProjects.HostFiles().Select(static pair => pair.Project).Distinct().Order(StringComparer.Ordinal)];

        foreach (string name in new[] { "SS", "ST", "TE", "TI", "TIW", "TLW", "WB", "WT" })
            CollectionAssert.Contains(projects, name, name);

        Assert.IsFalse(
            HostProjects.HostFiles().Any(static pair => pair.File.RelativePath.StartsWith("DarkUI/DarkUI.WPF/", StringComparison.Ordinal)),
            "DarkUI.WPF is the library, not a host.");
    }

    private static int Total(SortedDictionary<string, SortedDictionary<string, int>> table)
        => table.Values.Sum(static files => files.Values.Sum());
}
