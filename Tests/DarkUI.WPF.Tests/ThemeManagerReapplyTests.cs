using System.Windows;
using System.Windows.Media;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;
using DarkUiColors = DarkUI.WPF.Config.Colors;

namespace DarkUI.WPF.Tests;

/// <summary>
/// <see cref="ThemeManager.Reapply"/> decides from the current definition (<see cref="ThemeDefinition.IsBuiltIn"/>), not from the overload that ran last
/// (review 4 nit, R9 slice A1), and <see cref="ThemeManager.DarkBrightness"/> reapplies only the built-in Dark theme.
/// </summary>
[TestClass]
public class ThemeManagerReapplyTests
{
    [TestMethod]
    public void IsBuiltIn_IsTrueForTheTokenTableThemes_AndFalseForResolvedOnes()
    {
        foreach (var theme in Enum.GetValues<Theme>())
            Assert.IsTrue(ThemeDefinition.FromBuiltIn(theme).IsBuiltIn, theme.ToString());

        Assert.IsFalse(BuiltInThemes.DarkOriginal.GetDefinition().IsBuiltIn);
        Assert.IsFalse(ThemeResolver.Resolve("User", VsCodeThemeKind.Dark, new Dictionary<string, Color>(), new Dictionary<string, Color>()).IsBuiltIn);

        var empty = ThemeDefinition.FromBuiltIn(Theme.Dark) with { Sources = new Dictionary<string, TokenSource>() };

        Assert.IsFalse(empty.IsBuiltIn, "A definition without sources is not built in.");
    }

    [TestMethod]
    public void ABuiltInDefinition_AppliedAsADefinition_KeepsTheBrightnessOnReapply()
    {
        DarkUiTestHost.Run(() =>
        {
            float before = DarkUiColors.Brightness;

            try
            {
                var plain = ThemeDictionaryBuilder.Build(Theme.Dark, TokenTable.Instance, false);

                DarkUiColors.Brightness = 0.7f;

                var brightened = ThemeDictionaryBuilder.Build(Theme.Dark);
                string key = plain.Keys.OfType<string>().First(name => name.StartsWith("Color_", StringComparison.Ordinal) && plain[name] is Color color && brightened[name] is Color other && color != other);
                var expected = (Color)brightened[key];

                ThemeManager.Apply(ThemeDefinition.FromBuiltIn(Theme.Dark));

                Assert.AreEqual(expected, FindColor(key), "Apply(ThemeDefinition) of a built-in definition ignored the brightness.");

                DarkUiColors.Brightness = 0.6f;
                ThemeManager.Reapply();

                Assert.AreNotEqual(expected, FindColor(key), "Reapply did not take the new brightness.");
                Assert.AreEqual(Theme.Dark, ThemeManager.Current.BaseTheme);
                Assert.IsTrue(ThemeManager.Current.IsBuiltIn);
            }
            finally
            {
                DarkUiColors.Brightness = before;
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void AUserDefinition_StaysItselfOnReapply_AndIgnoresTheBrightness()
    {
        DarkUiTestHost.Run(() =>
        {
            float before = DarkUiColors.Brightness;

            try
            {
                var user = ThemeResolver.Resolve("User", VsCodeThemeKind.Dark, new Dictionary<string, Color>(), new Dictionary<string, Color>());

                ThemeManager.Apply(user);

                DarkUiColors.Brightness = 0.6f;
                ThemeManager.Reapply();

                Assert.AreSame(user, ThemeManager.Current);
                Assert.AreEqual(user.Colors["Color_Control_Background"], FindColor("Color_Control_Background"));
            }
            finally
            {
                DarkUiColors.Brightness = before;
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void DarkBrightness_ReappliesOnlyWhenTheCurrentThemeIsTheBuiltInDark()
    {
        DarkUiTestHost.Run(() =>
        {
            float before = DarkUiColors.Brightness;
            int changes = 0;

            void OnChanged(ThemeDefinition definition)
                => changes++;

            try
            {
                ThemeManager.ThemeDefinitionChanged += OnChanged;
                ThemeManager.DarkBrightness = 1.0;
                ThemeManager.Apply(Theme.Dark);
                changes = 0;

                ThemeManager.DarkBrightness = 0.8;

                Assert.AreEqual(1, changes, "Built-in Dark reapplies.");
                Assert.AreEqual(0.8, ThemeManager.DarkBrightness, 0.001);

                ThemeManager.DarkBrightness = ThemeManager.DarkBrightness;

                Assert.AreEqual(1, changes, "An unchanged value does not reapply.");

                ThemeManager.DarkBrightness = 0.1;

                Assert.AreEqual(2, changes);
                Assert.AreEqual(DarkUiColors.MinBrightness, ThemeManager.DarkBrightness, 0.001, "The value is clamped.");

                foreach (var other in new[] { BuiltInThemes.Light, BuiltInThemes.Black, BuiltInThemes.Classic, BuiltInThemes.DarkOriginal })
                {
                    ThemeManager.Apply(other);
                    changes = 0;

                    ThemeManager.DarkBrightness = 0.9;
                    ThemeManager.DarkBrightness = 0.7;

                    Assert.AreEqual(0, changes, other.Id);
                    Assert.AreEqual(other.Name, ThemeManager.Current.Name, other.Id);
                }

                ThemeManager.Apply(ThemeResolver.Resolve("User", VsCodeThemeKind.Dark, new Dictionary<string, Color>(), new Dictionary<string, Color>()));
                changes = 0;
                ThemeManager.DarkBrightness = 0.6;

                Assert.AreEqual(0, changes, "A user theme of the dark kind is not built-in Dark.");

                ThemeManager.Apply(BuiltInThemes.Dark);

                Assert.AreEqual(0.6, ThemeManager.DarkBrightness, 0.001, "The value waits for the next apply of Dark.");
            }
            finally
            {
                ThemeManager.ThemeDefinitionChanged -= OnChanged;
                ThemeManager.DarkBrightness = before;
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    private static Color FindColor(string key)
        => (Color)Application.Current.FindResource(key);
}
