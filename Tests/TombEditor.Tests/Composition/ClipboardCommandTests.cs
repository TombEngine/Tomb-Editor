using Microsoft.Extensions.DependencyInjection;
using TestSupport;
using TombEditor.Commands.CopyPaste;
using TombLib.Workbench.Commands;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Clipboard command group: it claims Cut, Copy and Paste of the Edit menu, and declares nothing else. What the three commands do is pinned by the characterization goldens.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ClipboardCommandTests
{
    [TestMethod]
    public void TheGroupClaimsCutCopyAndPaste_AndDeclaresNothingElse()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null);

            string[] expected = ["Cut", "Copy", "Paste"];
            var group = rig.Services.GetServices<ICommandContributor>().OfType<ClipboardCommandContributor>().Single();

            InteractiveClaim.Verify<ClipboardCommandContributor>(rig, expected);
            CollectionAssert.AreEquivalent(expected, group.CreateCommands(rig.Host).Select(static descriptor => descriptor.Id).ToArray());
        });
    }
}
