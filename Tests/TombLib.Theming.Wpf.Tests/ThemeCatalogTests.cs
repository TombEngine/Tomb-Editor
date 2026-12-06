using DarkUI.WPF.Theming.VsCode;
using TombLib.Theming.Wpf;

namespace TombLib.Theming.Wpf.Tests;

/// <summary>
/// The public shape of the catalog: lookup by identity, the dark flag of an entry, the text of an issue and the default options.
/// </summary>
[TestClass]
public class ThemeCatalogTests
{
    private static ThemeCatalogEntry Entry(string id, VsCodeThemeKind kind = VsCodeThemeKind.Dark)
        => new(id, id.ToUpperInvariant(), "Test", ThemeSource.Bundled, kind, FilePath: null);

    [TestMethod]
    public void Find_IgnoresCase_AndAnUnknownOrEmptyIdIsNull()
    {
        var catalog = new ThemeCatalog([Entry("a.one"), Entry("a.two")], []);

        Assert.AreSame(catalog.Entries[0], catalog.Find("A.ONE"));
        Assert.IsNull(catalog.Find("user.removed"));
        Assert.IsNull(catalog.Find(null));
        Assert.IsNull(catalog.Find(string.Empty));
        Assert.IsNull(ThemeCatalog.Empty.Find("a.one"));
        Assert.AreEqual(0, ThemeCatalog.Empty.Entries.Count);
        Assert.AreEqual(0, ThemeCatalog.Empty.Issues.Count);
    }

    [TestMethod]
    [DataRow(VsCodeThemeKind.Dark, true)]
    [DataRow(VsCodeThemeKind.HighContrastDark, true)]
    [DataRow(VsCodeThemeKind.Light, false)]
    [DataRow(VsCodeThemeKind.HighContrastLight, false)]
    public void IsDark_FollowsTheKind(VsCodeThemeKind kind, bool expected)
        => Assert.AreEqual(expected, Entry("x", kind).IsDark);

    [TestMethod]
    public void AnIssue_ToString_NamesTheFileAndThePlaceOfTheFault()
    {
        Assert.AreEqual("a.json(3,7): broken", new ThemeFileIssue("a.json", "broken", 3, 7).ToString());
        Assert.AreEqual("a.json: broken", new ThemeFileIssue("a.json", "broken").ToString());
    }

    [TestMethod]
    public void TheOptions_DefaultToTheFoldersBesideTheProgram()
    {
        var options = new AppThemeOptions(ThemeSelectionStore.InMemory(), "user");

        Assert.AreEqual(AppThemeOptions.DefaultBundledFolder, options.BundledFolder);
        Assert.AreEqual(Path.Combine(AppContext.BaseDirectory, "Resources", "Themes"), options.BundledFolder);
        Assert.AreEqual(Path.Combine(AppContext.BaseDirectory, "Configs", "Themes"), AppThemeOptions.ProgramUserFolder);
        Assert.IsNull(options.ExtractionFolder);
        Assert.AreEqual(TimeSpan.FromMilliseconds(400), options.Debounce);
        Assert.IsTrue(options.ShellFollowsTheme);
    }
}
