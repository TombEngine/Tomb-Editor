using System.Windows.Media;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests.Theming;

/// <summary>
/// The theme identity API of the consumer migration (R8 plan, C10): <see cref="ThemeDefinition.IsDark"/> answers from the kind, and
/// <see cref="ThemeManager.Reapply"/> applies the active theme again without dropping a user theme.
/// </summary>
[TestClass]
public class ThemeIdentityTests
{
    [TestMethod]
    public void IsDark_IsTrueForTheDarkKindsOnly()
    {
        foreach (var kind in Enum.GetValues<VsCodeThemeKind>())
        {
            var definition = ThemeResolver.Resolve("Sample", kind, new Dictionary<string, Color>(), new Dictionary<string, Color>());
            bool expected = kind is VsCodeThemeKind.Dark or VsCodeThemeKind.HighContrastDark;

            Assert.AreEqual(expected, definition.IsDark, kind.ToString());
        }
    }

    [TestMethod]
    public void IsDark_OfTheBuiltInThemes_IsTrueForDarkAndBlackAndFalseForLightAndClassic()
    {
        Assert.IsTrue(ThemeDefinition.FromBuiltIn(Theme.Dark).IsDark);
        Assert.IsTrue(ThemeDefinition.FromBuiltIn(Theme.Black).IsDark);
        Assert.IsFalse(ThemeDefinition.FromBuiltIn(Theme.Light).IsDark);
        Assert.IsFalse(ThemeDefinition.FromBuiltIn(Theme.WinRoomEdit).IsDark);
    }

    [TestMethod]
    public void Reapply_OfABuiltInTheme_AppliesItAgain()
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                var raised = new List<ThemeDefinition>();

                void OnChanged(ThemeDefinition definition)
                    => raised.Add(definition);

                ThemeManager.ThemeDefinitionChanged += OnChanged;

                try
                {
                    ThemeManager.Reapply();
                }
                finally
                {
                    ThemeManager.ThemeDefinitionChanged -= OnChanged;
                }

                Assert.AreEqual(1, raised.Count, theme.ToString());
                Assert.AreEqual(theme, raised[0].BaseTheme, theme.ToString());
                Assert.AreEqual(theme, Defaults.CurrentTheme, theme.ToString());
                Assert.IsTrue(raised[0].Sources.Values.All(static source => source == TokenSource.BuiltIn), theme.ToString());
            });
        }
    }

    [TestMethod]
    public void Reapply_OfAUserTheme_KeepsTheUserTheme()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var user = ThemeResolver.Resolve("My Theme", VsCodeThemeKind.Light, new Dictionary<string, Color>(), new Dictionary<string, Color>());

            ThemeManager.Apply(user);
            ThemeManager.Reapply();

            Assert.AreSame(user, ThemeManager.Current);
            Assert.AreEqual("My Theme", ThemeManager.Current.Name);
            Assert.IsFalse(ThemeManager.Current.IsDark);
        });
    }

    [TestMethod]
    public void Reapply_AfterAUserTheme_ThenABuiltInTheme_AppliesTheBuiltInTheme()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var user = ThemeResolver.Resolve("My Theme", VsCodeThemeKind.Light, new Dictionary<string, Color>(), new Dictionary<string, Color>());

            ThemeManager.Apply(user);
            ThemeManager.Apply(Theme.Black);
            ThemeManager.Reapply();

            Assert.AreEqual("Black", ThemeManager.Current.Name);
            Assert.IsTrue(ThemeManager.Current.IsDark);
        });
    }
}
