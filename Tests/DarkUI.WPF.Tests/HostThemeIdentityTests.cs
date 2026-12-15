using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// A host asks the theme for its kind (<c>ThemeManager.Current.IsDark</c>) and listens to <c>ThemeManager.ThemeDefinitionChanged</c>, not to the
/// <c>Theme</c> enum, <c>Defaults.CurrentTheme</c> and <c>ThemeManager.ThemeChanged</c>, which cannot tell two user themes of one base apart (R8
/// plan, section 2.2). R9 moved the last readers (the persisted setting of Tomb Editor is a theme id), so the end state is 0 in every project and
/// file; there is no ratchet.
/// </summary>
[TestClass]
public class HostThemeIdentityTests
{
    [TestMethod]
    public void NoHostFile_ReadsTheThemeEnum()
    {
        var reads = HostScans.ThemeIdentityReads();

        var problems = reads
            .SelectMany(static project => project.Value.Where(static file => file.Value > 0).Select(file => $"{project.Key}: {file.Key} has {file.Value}"))
            .ToList();

        Assert.AreEqual(
            0,
            problems.Count,
            "Use ThemeManager.Current.IsDark and ThemeManager.ThemeDefinitionChanged; a theme is chosen by its id (AppThemeService)."
            + Environment.NewLine + string.Join(Environment.NewLine, problems));
    }
}
