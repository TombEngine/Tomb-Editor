#nullable enable

using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.IO;
using System.Linq;
using System.Text.Json;
using TestSupport;

namespace WadTool.Tests;

[TestClass]
public class LocalizationKeyTests
{
    [TestMethod]
    public void EveryKeyThatAViewAsksFor_Resolves()
        => XamlLocalizationKeys.AssertAllResolve(XamlLocalizationKeys.FindKeys("WadTool"), minimumCount: 100);

    [TestMethod]
    public void NoSectionNameEndsWithATrimmedSuffix()
    {
        var root = XamlLocalizationKeys.FindRepositoryRoot();
        var json = File.ReadAllText(Path.Combine(root, "TombLib", "TombLib.WPF", "Resources", "Localization", "EN", "WadTool.json"));
        using var document = JsonDocument.Parse(json);

        var dead = document.RootElement.EnumerateObject()
            .Select(property => property.Name)
            .Where(name => name.EndsWith("Window") || name.EndsWith("View") || name.EndsWith("Page") || name.EndsWith("Dialog"))
            .ToList();

        Assert.AreEqual(0, dead.Count, "Sections that the lookup can never match: " + string.Join(", ", dead));
    }
}
