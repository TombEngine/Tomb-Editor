using System.Windows;
using System.Windows.Media;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests.Theming;

/// <summary>
/// A <see cref="ThemeDefinition"/> builds the same kind of palette as a built-in theme: the definition of each built-in theme, made from the
/// values of the token table, gives exactly the dictionary of <see cref="ThemeDictionaryBuilder.Build(Theme)"/>, and
/// <see cref="ThemeManager.Apply(ThemeDefinition)"/> swaps a resolved theme in.
/// </summary>
[TestClass]
public class ThemeDefinitionTests
{
    [TestMethod]
    public void TheDefinitionOfABuiltInTheme_BuildsTheSameDictionaryAsTheTheme()
    {
        var failures = new List<string>();

        DarkUiTestHost.Run(() =>
        {
            foreach (Theme theme in DarkUiTestHost.Themes)
            {
                var expected = ReferencePalette.Describe(ThemeDictionaryBuilder.Build(theme, TokenTable.Instance, false));
                var actual = ReferencePalette.Describe(ThemeDictionaryBuilder.Build(ThemeDefinition.FromBuiltIn(theme)));

                foreach ((string key, string line) in expected)
                {
                    if (!actual.TryGetValue(key, out string? other))
                        failures.Add($"{theme}: {key} is missing from the definition's dictionary.");
                    else if (!string.Equals(line, other, StringComparison.Ordinal))
                        failures.Add($"{theme}: {key} is '{other}', expected '{line}'.");
                }

                foreach (string key in actual.Keys.Where(key => !expected.ContainsKey(key)))
                    failures.Add($"{theme}: {key} is only in the definition's dictionary.");

                Assert.IsTrue(expected.Count > 250, $"{theme}: only {expected.Count} keys were compared.");
            }
        });

        Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures.Take(20)));
    }

    [TestMethod]
    public void TheDefinitionOfABuiltInTheme_HasEveryTokenAndNoIssue()
    {
        var table = TokenTable.Instance;

        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            var definition = ThemeDefinition.FromBuiltIn(theme);

            Assert.AreEqual(table.Tokens.Count + table.LegacyTokens.Count, definition.Colors.Count, theme.ToString());
            Assert.AreEqual(0, definition.Issues.Count);
            Assert.IsTrue(definition.Sources.Values.All(static source => source == TokenSource.BuiltIn));
            Assert.AreEqual(theme, definition.BaseTheme);
        }
    }

    [TestMethod]
    public void AResolvedThemeBuildsADictionaryWithItsColours_AndTheOldKeysOfItsBaseTheme()
    {
        var red = Color.FromRgb(0xFF, 0x00, 0x00);
        var definition = ThemeResolver.Resolve(
            "Red", VsCodeThemeKind.Dark, new Dictionary<string, Color>(), new Dictionary<string, Color> { ["Color_Control_Background"] = red });
        var dark = ThemeDictionaryBuilder.Build(Theme.Dark, TokenTable.Instance, false);

        DarkUiTestHost.Run(() =>
        {
            var built = ThemeDictionaryBuilder.Build(definition);

            Assert.AreEqual(red, built["Color_Control_Background"]);
            Assert.AreEqual(red, ((SolidColorBrush)built["Brush_Background_ClickableControl"]).Color);
            Assert.IsTrue(((SolidColorBrush)built["Brush_Control_Background"]).IsFrozen);

            // The resources that no token reproduces come from the base theme, here Dark.
            Assert.AreEqual(dark["Opacity_DisabledContent"], built["Opacity_DisabledContent"]);
            Assert.AreEqual(dark.Count, built.Count);
        });
    }

    [TestMethod]
    public void ApplyingADefinition_ReplacesThePaletteOfALiveApplication_AndATheThemeComesBack()
    {
        var green = Color.FromRgb(0x00, 0xFF, 0x00);
        var definition = ThemeResolver.Resolve(
            "Green", VsCodeThemeKind.Light, new Dictionary<string, Color>(), new Dictionary<string, Color> { ["Color_Surface"] = green });
        Theme? announced = null;

        void OnThemeChanged(Theme theme) => announced = theme;

        DarkUiTestHost.Run(() =>
        {
            ThemeManager.ThemeChanged += OnThemeChanged;

            try
            {
                ThemeManager.Apply(definition);

                Assert.AreEqual(green, Application.Current.Resources["Color_Surface"]);
                Assert.AreEqual(green, ((SolidColorBrush)Application.Current.Resources["Brush_Background"]).Color);
                Assert.AreEqual(Theme.Light, announced);

                ThemeManager.Apply(Theme.Dark);

                Assert.AreEqual(Color.FromRgb(0x3C, 0x3F, 0x41), Application.Current.Resources["Color_Surface"]);
                Assert.AreEqual(Theme.Dark, announced);
            }
            finally
            {
                ThemeManager.ThemeChanged -= OnThemeChanged;
            }
        });
    }
}
