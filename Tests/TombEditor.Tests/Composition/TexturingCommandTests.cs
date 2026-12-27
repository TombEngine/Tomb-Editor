using Microsoft.Extensions.DependencyInjection;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Texturing;
using TombEditor.Tests.Infrastructure;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Texturing command group: the claim of the Textures commands, without the opacity of a portal.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TexturingCommandTests
{
    private static readonly string[] s_portalOpacityCommands = ["ToggleNoOpacity", "ToggleOpacity", "ToggleOpacity2"];

    [TestMethod]
    public void TheGroupClaimsTheTexturesCommands_AndLeavesThePortalOpacityToTheSectorsGroup()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var rig = GroupHostRig.Create(workspace);

            string[] expected = [.. CommandHandler.Commands.Where(static command => command.Type == CommandType.Textures).Select(static command => command.Name).Except(s_portalOpacityCommands)];
            string[] claimedBySectors = [.. rig.Services.GetServices<ICommandGroup>().OfType<SectorsCommandContributor>().Single().ClaimedIds];

            Assert.IsTrue(expected.Length > 20, "The group holds the whole Textures section of the menu and the keys.");
            InteractiveClaim.Verify<TexturingCommandContributor>(rig, expected);

            foreach (string id in s_portalOpacityCommands)
            {
                CollectionAssert.Contains(claimedBySectors, id, id + " changes the selected portal, beside the toggle of its classic mirror.");
                Assert.AreEqual(CommandType.Textures, CommandHandler.GetCommand(id).Type, id);
            }
        });
    }
}
