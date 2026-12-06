using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// A host asks the theme for its kind (<c>ThemeManager.Current.IsDark</c>) and listens to <c>ThemeManager.ThemeDefinitionChanged</c>, not to the
/// <c>Theme</c> enum, <c>Defaults.CurrentTheme</c> and <c>ThemeManager.ThemeChanged</c>, which cannot tell two user themes of one base apart (R8
/// plan, section 2.2). The ceiling of each project is the number of reads today. The target is 0 everywhere except the persisted setting of
/// <c>TombEditor/Configuration.cs</c> and <c>TombEditor/Program.cs</c>, which R9 moves.
/// </summary>
[TestClass]
public class HostThemeIdentityTests
{
    [TestMethod]
    public void TheReadsOfTheThemeEnum_StayWithinTheCeilingOfEachProject()
        => HostRatchets.Check(
            "HostThemeIdentity",
            HostScans.ThemeIdentityReads(),
            "Use ThemeManager.Current.IsDark and ThemeManager.ThemeDefinitionChanged; slices I1, T1 and S1 of the R8 plan move the existing readers.");
}
