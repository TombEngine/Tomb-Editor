#nullable enable

using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.IO;
using System.Linq;
using TestSupport;
using System.Text.Json;

namespace WadTool.Tests;

[TestClass]
public class LocalizationKeyTests
{
    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(Directory.GetCurrentDirectory());

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AGENTS.md")))
            directory = directory.Parent;

        Assert.IsNotNull(directory, "Repository root not found.");
        return directory.FullName;
    }

    [TestMethod]
    public void EveryKeyThatAViewAsksFor_Resolves()
        => XamlLocalizationKeys.AssertAllResolve(XamlLocalizationKeys.FindKeys("WadTool"), minimumCount: 100);

    [TestMethod]
    public void NoSectionNameEndsWithATrimmedSuffix()
    {
        var root = FindRepositoryRoot();
        var json = File.ReadAllText(Path.Combine(root, "TombLib", "TombLib.WPF", "Resources", "Localization", "EN", "WadTool.json"));
        using var document = JsonDocument.Parse(json);

        var dead = document.RootElement.EnumerateObject()
            .Select(property => property.Name)
            .Where(name => name.EndsWith("Window") || name.EndsWith("View") || name.EndsWith("Page") || name.EndsWith("Dialog"))
            .ToList();

        Assert.AreEqual(0, dead.Count, "Sections that the lookup can never match: " + string.Join(", ", dead));
    }
}
