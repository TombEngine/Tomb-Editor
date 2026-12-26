using TombEditor.Features.DockableViews.SectorOptionsPanel;
using TombEditor.Tests.Infrastructure;
using TombLib.Icons;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.DockableViews.SectorOptions;

/// <summary>
/// The icons of the two buttons of the Sector Options panel that sit on no colored tile follow the theme, like the other icons of the tools.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SectorOptionsViewModelTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR3, "Sectortype/MinecartLeft", "Sectortype/MinecartRight")]
    [DataRow(TRVersion.Game.TombEngine, "Sectortype/TriggerTriggerer", "Sectortype/Beetle")]
    public void TheIconsOfTheButtonsWithoutATile_AreTheImagesThatFollowTheTheme(TRVersion.Game version, string triggerer, string beetle)
    {
        using var workspace = Workspace.Create(version);
        var panel = workspace.MakePanel<SectorOptionsViewModel>();

        Assert.AreSame(IconSources.LoadLive(triggerer), panel.TriggerTriggererIcon);
        Assert.AreSame(IconSources.LoadLive(beetle), panel.BeetleIcon);

        panel.Cleanup();
    }
}
