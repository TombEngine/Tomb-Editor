using System.Windows.Media;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests.Theming;

/// <summary>
/// The startup path of a built-in theme (rework plan, review 1 later item 8): <c>ThemeManager.Apply(Theme)</c> must not read the embedded VS Code
/// colour defaults, a 3,247-line JSON file that only a user theme needs. Other tests of the process may have loaded the file already, so the check
/// counts the reads of <see cref="VsCodeColorDefaults.Instance"/> instead of asking whether the file is loaded.
/// </summary>
[TestClass]
public class BuiltInThemeStartupTests
{
    [TestMethod]
    public void ApplyingABuiltInTheme_DoesNotReadTheVsCodeColorDefaults()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            int before = VsCodeColorDefaults.AccessCount;

            foreach (Theme theme in Enum.GetValues<Theme>())
            {
                ThemeManager.Apply(theme);

                _ = ThemeDefinition.FromBuiltIn(theme);
                _ = ThemeManager.Current;
            }

            Assert.AreEqual(before, VsCodeColorDefaults.AccessCount, "Applying a built-in theme read the VS Code colour defaults.");
        });
    }

    [TestMethod]
    public void ApplyingABuiltInThemeById_DoesNotReadTheVsCodeColorDefaults()
    {
        // The themes with a palette (every built-in theme but Dark (Original)) take the token-table path of Apply(BuiltInTheme).
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            int before = VsCodeColorDefaults.AccessCount;

            ThemeManager.Apply(BuiltInThemes.Dark);

            Assert.AreEqual(before, VsCodeColorDefaults.AccessCount, "Applying the built-in Dark read the VS Code colour defaults.");

            foreach (var theme in BuiltInThemes.All.Where(static theme => theme.Palette is not null))
            {
                ThemeManager.Apply(theme);

                _ = theme.GetDefinition();
            }

            Assert.AreEqual(before, VsCodeColorDefaults.AccessCount, "Applying a built-in theme with a palette read the VS Code colour defaults.");
        });
    }

    [TestMethod]
    public void ResolvingAUserTheme_ReadsTheVsCodeColorDefaults()
    {
        // The control of the test above: the counter does move when the defaults are read.
        int before = VsCodeColorDefaults.AccessCount;

        _ = ThemeResolver.Resolve("Empty", VsCodeThemeKind.Dark, new Dictionary<string, Color>(), new Dictionary<string, Color>());

        Assert.IsTrue(VsCodeColorDefaults.AccessCount > before, "The counter did not move when a user theme was resolved.");
    }
}
