using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;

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

    // The scans run on a fixture and not on the repository: the app lanes bring every count of the repository to 0, and a test that needs a
    // form to exist there would fail in the slice that removes the last one. The fixture holds each form once, so each count is exact.
    [TestMethod]
    public void EachScan_CountsEachKnownFormOnce()
    {
        string aliasKey = TokenTable.Instance.Aliases.First(static alias => !alias.Key.Contains("Highlight", StringComparison.Ordinal)).Key;
        var xaml = new SourceFile("TombEditor/Fixture.xaml", SourceScanner.StripXamlComments(FixtureXaml(aliasKey)));
        var code = new SourceFile("TombEditor/Fixture.cs", SourceScanner.StripCSharpComments(FixtureCode(aliasKey)));
        (string, SourceFile)[] files = [("TE", xaml), ("TE", code)];

        Assert.AreEqual(2, Total(HostScans.AliasReads(files)), "alias reads: the resource reference and the string literal, not the comment");
        Assert.AreEqual(1, Total(HostScans.OverlayPairReads(files)), "overlay pair reads");
        Assert.AreEqual(2, Total(HostScans.DefaultsReads(files)), "Defaults uses: the static in XAML and the C# read, not CurrentTheme");
        Assert.AreEqual(4, Total(HostScans.ThemeIdentityReads(files)), "theme identity reads: CurrentTheme, ThemeChanged, a theme member and BaseTheme");
        Assert.AreEqual(4, Total(HostScans.CSharpColourLiterals(files)), "C# colour literals: FromRgb with constants, Brushes.X, Colors.X and a hex string, not Colors.Transparent, not Colors.Brightness (no colour) and not a FromArgb of a token colour");
        Assert.AreEqual(1, Total(HostScans.PrimitiveCornerRadii(files)), "primitive literal radii");
        Assert.AreEqual(1, Total(HostScans.OtherCornerRadii(files)), "other literal radii");
        Assert.AreEqual(1, HostScans.LocalTemplates(files).Count, "local templates");
        Assert.AreEqual(2, HostScans.ColourLiterals(files).Count, "colour literals: a hex value and a named colour");
        Assert.AreEqual("TE", HostScans.AliasReads(files).Single(static pair => pair.Value.Count > 0).Key, "the counts go to the project of the file");
    }

    [TestMethod]
    public void EachScan_FindsNothingInAFileWithoutTheForms()
    {
        var plain = new SourceFile("TombEditor/Plain.xaml", "<ResourceDictionary xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><Border Background=\"{DynamicResource Brush_Surface}\" /></ResourceDictionary>");
        (string, SourceFile)[] files = [("TE", plain)];

        Assert.AreEqual(0, Total(HostScans.AliasReads(files)), "alias reads");
        Assert.AreEqual(0, Total(HostScans.OverlayPairReads(files)), "overlay pair reads");
        Assert.AreEqual(0, Total(HostScans.DefaultsReads(files)), "Defaults uses");
        Assert.AreEqual(0, Total(HostScans.ThemeIdentityReads(files)), "theme identity reads");
        Assert.AreEqual(0, Total(HostScans.CSharpColourLiterals(files)), "C# colour literals");
        Assert.AreEqual(0, Total(HostScans.OtherCornerRadii(files)), "other literal radii");
        Assert.AreEqual(0, HostScans.LocalTemplates(files).Count, "local templates");
        Assert.AreEqual(0, HostScans.ColourLiterals(files).Count, "colour literals");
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

    private static string FixtureXaml(string aliasKey)
        => $$"""
            <ResourceDictionary
                xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                xmlns:darkUI="clr-namespace:DarkUI.WPF;assembly=DarkUI.WPF">
                <!-- {DynamicResource {{aliasKey}}} in a comment is not a read. -->
                <SolidColorBrush x:Key="Alias" Color="{DynamicResource {{aliasKey}}}" />
                <SolidColorBrush x:Key="Pair" Color="{DynamicResource Legacy_Overlay_Fixture}" />
                <Thickness x:Key="Padding">{x:Static darkUI:Defaults.Padding}</Thickness>
                <Style TargetType="Button">
                    <Setter Property="CornerRadius" Value="4" />
                </Style>
                <Border CornerRadius="3" Background="Red" />
                <ControlTemplate TargetType="TextBox" />
                <SolidColorBrush Color="#FF0000" />
            </ResourceDictionary>
            """;

    private static string FixtureCode(string aliasKey)
        => $$"""
            using System.Windows.Media;
            using DarkUI.WPF;

            // Defaults.Comment and "{{aliasKey}}" in a comment are not reads.
            internal class Fixture
            {
                private void Run()
                {
                    var padding = Defaults.Padding;
                    var theme = Defaults.CurrentTheme;
                    var kind = ThemeManager.Current.BaseTheme;
                    var key = "{{aliasKey}}";
                    var tint = Color.FromRgb(1, 2, 3);
                    var derived = Color.FromArgb(40, tint.R, tint.G, tint.B);
                    var back = Brushes.Red;
                    var mark = Colors.Black;
                    var none = Colors.Transparent;
                    var level = Colors.Brightness;
                    var text = "#FF8800";

                    ThemeManager.ThemeChanged += null;
                    var dark = Theme.Dark;
                }
            }
            """;

    private static int Total(SortedDictionary<string, SortedDictionary<string, int>> table)
        => table.Values.Sum(static files => files.Values.Sum());
}
