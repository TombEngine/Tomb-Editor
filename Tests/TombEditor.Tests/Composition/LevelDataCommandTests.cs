using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.LevelSetup;
using TombEditor.Commands.Volumes;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The command groups of the level data: the claims of the Volumes and the Level setup group.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LevelDataCommandTests
{
    [TestMethod]
    public void TheVolumesGroupClaimsTheTwoEventSetEditorsOfTheEditMenu()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null);

            InteractiveClaim.Verify<VolumesCommandContributor>(rig, ["EditVolumeEventSets", "EditGlobalEventSets"]);
        });
    }

    [TestMethod]
    public void TheLevelSetupGroupClaimsTheWadAndSoundCatalogCommands_AsInteractiveWrappersWithTheTitlesOfBefore()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null);

            InteractiveClaim.Verify<LevelSetupCommandContributor>(rig, LevelSetupCommandContributor.InteractiveCommandIds);

            foreach (string id in LevelSetupCommandContributor.InteractiveCommandIds)
                Assert.AreEqual(CommandType.Objects, CommandHandler.GetCommand(id).Type, id);
        });
    }
}
