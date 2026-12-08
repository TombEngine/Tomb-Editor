using DarkUI.WPF.Theming;
using System.Text.Json;
using System.Windows.Media;
using TombLib.WPF.Theming;

namespace TombLib.Theming.Wpf.Tests;

/// <summary>
/// Every theme that the tools ship (the DarkUI themes and the bundled files, among them One Dark Pro and Tokyo Night) draws a combo box, a text
/// box, a number box, a check box and a button that can be seen on the surfaces where they sit: the window background and the sunken and header
/// backgrounds of a panel or a group. The edge or the fill of each control is at least 1.5:1 to the surface (owner item F79, where the combo
/// boxes of One Dark Pro had no border and a fill that is the color of the window). The controls and their fills are the table of
/// <see cref="ThemeResolver.ControlEdgeFills"/>. A soft edge that a theme was authored with is in <see cref="s_softEdges"/>, with its floor and its
/// reason; nothing else may fall under 1.5:1.
/// </summary>
[TestClass]
public class ControlEdgeVisibilityTests
{
    private const double MinimumRatio = 1.5;
    private const double Floor = 1.2;
    private const string Dropdown = "Color_Dropdown_Border";
    private const string Input = "Color_Input_Border";
    private const string Button = "Color_Button_Border";

    private static readonly string[] s_surfaces = ["Color_Surface", "Color_Surface_Header", "Color_Surface_Sunken"];

    // The soft edges that a shipped theme was authored with, each with the least ratio that it keeps. A theme that is not here, or an edge under its floor, fails.
    private static readonly SoftEdge[] s_softEdges =
    [
        .. SoftEdges(["DarkUI Dark"], 1.35, "Dark refined A (R7): the owner chose #4F5355, 1.36:1 to the window, over the harder #5C5C5C."),
        .. SoftEdges(["DarkUI Light"], 1.25, "Light is a soft theme by design (R7): its borders are #CECECE and #D4D4D4 on #F8F8F8."),
        .. SoftEdges(["DarkUI Black"], 1.45, "Black is #262626 and #333333 on #0D0D0D (1.28:1 to 1.48:1); the header surface is a step lighter.", Dropdown, Input),
        .. SoftEdges(["DarkUI Black"], 1.2, "The Black button border is #262626 (R7), 1.24:1 to the header surface #121212.", Button),
        .. SoftEdges(["VS15", "Monokai", "Obsidian", "SharpLua Classic", "Tomorrow Night"], 1.35, "A TombIDE dark theme that is based on Dark and keeps its #4F5355 edges."),
        .. SoftEdges(["NG Center", "Tomorrow"], 1.25, "A TombIDE light theme that is based on Light and keeps its soft #CECECE edges."),
        .. SoftEdges(["Light Modern"], 1.45, "VS Code's own dropdown.border of Light Modern, #CECECE on #F8F8F8, which VS Code shows as it is.", Dropdown),
        .. SoftEdges(["Tokyo Night Light"], 1.2, "The author's dropdown.border of Tokyo Night Light, 1.25:1 to the window; a fill that is 1.15:1 carries it.", Dropdown)
    ];

    [TestMethod]
    public void EveryTheme_GivesEachControlAVisibleEdgeOrFill()
    {
        var failures = new List<string>();
        var used = new HashSet<SoftEdge>();

        foreach ((string themeName, ThemeDefinition definition) in LoadAllThemes())
        {
            foreach ((string edgeToken, IReadOnlyList<string> fillTokens) in ThemeResolver.ControlEdgeFills)
            {
                foreach (string fillToken in fillTokens)
                {
                    foreach (string surfaceName in s_surfaces)
                    {
                        Color surface = definition.Colors[surfaceName];
                        double edge = ColorContrast.GetRatio(ThemeResolver.ComposeOver(definition.Colors[edgeToken], surface), surface);
                        double fill = ColorContrast.GetRatio(ThemeResolver.ComposeOver(definition.Colors[fillToken], surface), surface);

                        if (edge >= MinimumRatio || fill >= MinimumRatio)
                            continue;

                        SoftEdge? allowed = s_softEdges.FirstOrDefault(soft => soft.Theme == themeName && soft.EdgeToken == edgeToken);

                        if (allowed is not null && edge >= allowed.MinimumRatio)
                            used.Add(allowed);
                        else
                            failures.Add($"{themeName}: {edgeToken} on {fillToken} over {surfaceName}: edge {edge:0.00}:1, fill {fill:0.00}:1 ({definition.Sources[edgeToken]})");
                    }
                }
            }
        }

        Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
        CollectionAssert.AreEquivalent(
            s_softEdges.Select(static soft => soft.Theme + " " + soft.EdgeToken).ToArray(),
            used.Select(static soft => soft.Theme + " " + soft.EdgeToken).ToArray(),
            "an entry of the soft edge list that no theme needs any more is removed");
    }

    [TestMethod]
    public void TheSoftEdgeList_KeepsAFloorAndGivesAReason()
    {
        foreach (SoftEdge soft in s_softEdges)
        {
            Assert.IsTrue(soft.MinimumRatio >= Floor, $"{soft.Theme} {soft.EdgeToken} is allowed under the floor of {Floor}:1.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(soft.Reason), $"{soft.Theme} {soft.EdgeToken} has no reason.");
        }
    }

    [TestMethod]
    public void TheSweep_CoversTheDarkUiThemesAndEveryBundledTheme_OneDarkProAndTokyoNightAmongThem()
    {
        string[] names = [.. LoadAllThemes().Select(static theme => theme.Name)];
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppThemeOptions.DefaultBundledFolder, ThemeFileLoader.ManifestFileName)));
        int bundled = manifest.RootElement.GetProperty("themes").GetArrayLength();

        Assert.AreEqual(BuiltInThemes.All.Count + bundled, names.Length);
        CollectionAssert.IsSubsetOf(new[] { "DarkUI Dark", "DarkUI Light", "One Dark Pro", "Tokyo Night" }, names);
    }

    [TestMethod]
    public void OneDarkPro_ComboBoxIsNotTheColorOfItsSurface()
    {
        // Owner item F79: dropdown.border, dropdown.background and sideBar.background of One Dark Pro are one color.
        ThemeDefinition definition = LoadAllThemes().Single(static theme => theme.Name == "One Dark Pro").Definition;

        Assert.AreNotEqual(definition.Colors["Color_Surface"], definition.Colors["Color_Dropdown_Border"]);
        Assert.IsTrue(ColorContrast.GetRatio(definition.Colors["Color_Dropdown_Border"], definition.Colors["Color_Surface"]) >= MinimumRatio);
    }

    private static IEnumerable<(string Name, ThemeDefinition Definition)> LoadAllThemes()
    {
        foreach (BuiltInTheme theme in BuiltInThemes.All)
            yield return ("DarkUI " + theme.Name, theme.GetDefinition());

        var bundled = new ThemeFileLoader().ReadBundled(AppThemeOptions.DefaultBundledFolder);

        Assert.AreEqual(0, bundled.Issues.Count, string.Join(Environment.NewLine, bundled.Issues));

        foreach (ThemeCatalogEntry entry in bundled.Entries)
            yield return (entry.Label, ThemeLoad.Resolve(entry.Label, entry.Loaded.Required()));
    }

    private static IEnumerable<SoftEdge> SoftEdges(string[] themes, double minimum, string reason, params string[] tokens)
        => themes.SelectMany(theme => (tokens.Length > 0 ? tokens : [Dropdown, Input, Button]).Select(token => new SoftEdge(theme, token, minimum, reason)));

    // A soft edge that a theme was authored with: the edge is at least MinimumRatio to every surface that it is under 1.5:1 to.
    private sealed record SoftEdge(string Theme, string EdgeToken, double MinimumRatio, string Reason);
}
