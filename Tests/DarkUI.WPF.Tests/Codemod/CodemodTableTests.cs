using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Media;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using R8Codemod;

namespace DarkUI.WPF.Tests.Codemod;

/// <summary>
/// The tables of the codemod, read from the real files of DarkUI.WPF: the rename of an old key keeps its value on all four themes, the metric map follows
/// <c>Defaults</c> and <c>Metrics.xaml</c>, and the guards and the codemod find the same uses in the repository.
/// </summary>
[TestClass]
public class CodemodTableTests
{
    [TestMethod]
    public void TheRenames_ReadTheAliasesOfTheTokenFile()
    {
        var (renames, _) = CodemodRunner.LoadTables(RepoPaths.Root);

        Assert.AreEqual(TokenTable.Instance.Aliases.Count, renames.Count);
        Assert.AreEqual("Brush_Surface", renames.Decide("Brush_Background").NewKey);
        Assert.AreEqual("Color_Surface", renames.Decide("Color_Background").NewKey);
        Assert.AreEqual("Brush_Surface_Sunken", renames.Decide("Brush_Background_Low").NewKey);
        Assert.AreEqual("Brush_Border_Strong", renames.Decide("Brush_Border_High").NewKey);
        Assert.IsNull(renames.Decide("Brush_HoverHighlight").NewKey);
        Assert.IsNull(renames.Decide("Opacity_HoveredHighlight").NewKey);
        Assert.IsNull(renames.Decide("[ResourceKeys.Background]").NewKey);
        Assert.IsTrue(renames.RenamedCount > 30, "The renames are not read.");
    }

    [TestMethod]
    public void EveryRename_HasTheSameValueAsItsOldKey_OnAllFourThemes()
    {
        var (renames, _) = CodemodRunner.LoadTables(RepoPaths.Root);

        DarkUiTestHost.Run(() =>
        {
            foreach (Theme theme in DarkUiTestHost.Themes)
            {
                var dictionary = ThemeDictionaryBuilder.Build(theme, TokenTable.Instance, false);

                foreach (var (oldKey, decision) in renames.All().Where(static pair => pair.Value.NewKey is not null))
                {
                    string newKey = decision.NewKey ?? string.Empty;

                    Assert.IsTrue(dictionary.Contains(oldKey), $"{theme}: {oldKey} is not defined.");
                    Assert.IsTrue(dictionary.Contains(newKey), $"{theme}: {oldKey} renames to {newKey}, which is not defined.");
                    Assert.IsFalse(renames.IsAlias(newKey), $"{newKey} is an old key itself.");
                    Assert.AreEqual(Describe(dictionary[oldKey]), Describe(dictionary[newKey]), $"{theme}: {oldKey} to {newKey}");
                    Assert.AreEqual(dictionary[oldKey]?.GetType(), dictionary[newKey]?.GetType(), $"{theme}: {oldKey} to {newKey}");
                }
            }
        });
    }

    [TestMethod]
    public void EveryRefusedKey_HasAReason()
    {
        var (renames, _) = CodemodRunner.LoadTables(RepoPaths.Root);

        foreach (var (key, decision) in renames.All())
            Assert.IsTrue((decision.NewKey is not null) ^ !string.IsNullOrEmpty(decision.Reason), key);
    }

    [TestMethod]
    public void TheMetricMap_FollowsDefaultsAndMetrics()
    {
        var (_, metrics) = CodemodRunner.LoadTables(RepoPaths.Root);

        Assert.AreEqual("Metric_SmallThicknessWidth", metrics.Decide("SmallThicknessWidth").NewKey);
        Assert.AreEqual("Metric_MediumThickness", metrics.Decide("MediumThickness").NewKey);
        Assert.AreEqual("Metric_TitleBar_Height", metrics.Decide("TitleBar_Height").NewKey);
        Assert.IsNull(metrics.Decide("CurrentTheme").NewKey);
        Assert.IsTrue(metrics.RenamedCount > 80, "The metric map is not read.");

        // Every member that MetricParityTests expects a resource for is renamed: the same rule, read from the same two files.
        foreach (var (member, decision) in metrics.All())
        {
            if (decision.NewKey is null)
                Assert.IsTrue(member == "CurrentTheme", $"{member} is refused: {decision.Reason}");
        }
    }

    [TestMethod]
    public void TheCodemodAndTheGuards_FindTheSameUsesInTheRepository()
    {
        var report = R8Codemod.CodemodRunner.Run(new CodemodOptions(RepoPaths.Root, [RepoPaths.Root], RewriteOptions.All, false));

        Assert.AreEqual(0, report.Problems.Count, string.Join("; ", report.Problems));
        AssertSame("alias", HostScans.AliasReads(), report, UseKind.Alias);
        AssertSame("defaults", HostScans.DefaultsReads(), report, UseKind.Defaults);
    }

    private static void AssertSame(string name, SortedDictionary<string, SortedDictionary<string, int>> guard, CodemodReport report, UseKind kind)
    {
        foreach (var (project, files) in guard)
        {
            var found = report.Files.Where(file => file.Project == project && file.Result.Found(kind) > 0)
                .ToDictionary(static file => file.RelativePath, file => file.Result.Found(kind), StringComparer.Ordinal);

            Assert.AreEqual(
                string.Join(", ", files.Select(static pair => $"{pair.Key}={pair.Value}")),
                string.Join(", ", found.OrderBy(static pair => pair.Key, StringComparer.Ordinal).Select(static pair => $"{pair.Key}={pair.Value}")),
                $"{name} uses of {project}: the codemod and the guard disagree.");
        }
    }

    private static string Describe(object? value)
        => value switch
        {
            Color color => color.ToString(),
            SolidColorBrush brush => $"{brush.Color}@{brush.Opacity}",
            _ => value?.ToString() ?? "null"
        };

    [TestMethod]
    public void TheOverlayPairKeys_AreTheOnesThatTheGuardCounts()
    {
        var pattern = (Regex)typeof(HostScans).GetMethod("OverlayPairKey", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, null)!;

        foreach (string key in new[]
        {
            "Brush_HoverHighlight", "Brush_CheckedHighlight", "Color_PressHighlight", "HoveredHighlight", "Legacy_Overlay_Hover_Opaque", "Opacity_HoveredHighlight",
            "Opacity_Highlight", "Brush_Background", "Brush_Button_Border_Checked", "Color_Overlay_Hover", "Opacity_Disabled"
        })
        {
            Assert.AreEqual(pattern.IsMatch(key), OverlayPairKeys.IsMatch(key), key);
        }
    }
}
