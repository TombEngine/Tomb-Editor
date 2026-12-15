using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The hosts move from <c>{x:Static darkUI:Defaults.X}</c> and <c>Defaults.X</c> to the <c>Metric_X</c> resources. The
/// ceiling of each project is the number of uses; <c>Defaults.CurrentTheme</c> is counted by <see cref="HostThemeIdentityTests"/> instead.
/// </summary>
[TestClass]
public class HostDefaultsStaticTests
{
    [TestMethod]
    public void TheUsesOfDefaults_StayWithinTheCeilingOfEachProject()
        => HostRatchets.Check(
            "HostDefaultsStatic",
            HostScans.DefaultsReads(),
            "Use {StaticResource Metric_X} in XAML (the Defaults member has the same name); run Tools/R8Codemod, which rewrites the member to the resource.");
}
