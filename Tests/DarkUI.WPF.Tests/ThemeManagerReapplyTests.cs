using System.Windows;
using System.Windows.Media;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests;

/// <summary>
/// <see cref="ThemeManager.Reapply"/> decides from the current definition (<see cref="ThemeDefinition.IsBuiltIn"/>), not from the overload that ran last
/// (review 4 nit, R9 slice A1). The brightness option of Dark is gone (F43): no member of DarkUI.WPF names it any more.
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
    public void ABuiltInDefinition_AppliedAsADefinition_IsTheTokenTableTheme_AndStaysItOnReapply()
    {
        DarkUiTestHost.Run(() =>
        {
            try
            {
                var plain = ThemeDictionaryBuilder.Build(Theme.Dark, TokenTable.Instance);
                string key = plain.Keys.OfType<string>().First(name => name.StartsWith("Color_", StringComparison.Ordinal) && plain[name] is Color);

                ThemeManager.Apply(ThemeDefinition.FromBuiltIn(Theme.Dark));

                Assert.AreEqual((Color)plain[key], FindColor(key));

                ThemeManager.Reapply();

                Assert.AreEqual((Color)plain[key], FindColor(key));
                Assert.AreEqual(Theme.Dark, ThemeManager.Current.BaseTheme);
                Assert.IsTrue(ThemeManager.Current.IsBuiltIn);
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void AUserDefinition_StaysItselfOnReapply()
    {
        DarkUiTestHost.Run(() =>
        {
            try
            {
                var user = ThemeResolver.Resolve("User", VsCodeThemeKind.Dark, new Dictionary<string, Color>(), new Dictionary<string, Color>());

                ThemeManager.Apply(user);
                ThemeManager.Reapply();

                Assert.AreSame(user, ThemeManager.Current);
                Assert.AreEqual(user.Colors["Color_Control_Background"], FindColor("Color_Control_Background"));
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void NoPublicMemberOfDarkUiWpf_NamesTheBrightnessOption()
    {
        var names = typeof(ThemeManager).Assembly.GetExportedTypes()
            .SelectMany(static type => type.GetMembers(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly).Select(member => type.FullName + "." + member.Name).Append(type.FullName ?? type.Name))
            .Where(static name => name.Contains("Brightness", StringComparison.Ordinal))
            .ToList();

        Assert.AreEqual(0, names.Count, string.Join(Environment.NewLine, names));
    }

    private static Color FindColor(string key)
        => (Color)Application.Current.FindResource(key);
}
