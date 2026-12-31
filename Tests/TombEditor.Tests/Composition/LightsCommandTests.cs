using TestSupport;
using TombEditor.Commands.Lights;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Lights command group: the claim of the Add light commands and of the ambient light command.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LightsCommandTests
{
    [TestMethod]
    public void TheGroupClaimsTheAddLightCommandsAndTheAmbientLightCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null);

            InteractiveClaim.Verify<LightsCommandContributor>(rig, ["AddPointLight", "AddShadow", "AddSunLight", "AddSpotLight", "AddEffectLight", "AddFogBulb", "EditAmbientLight"]);
        });
    }
}
