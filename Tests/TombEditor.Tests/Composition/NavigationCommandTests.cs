using TestSupport;
using TombEditor.Commands.Navigation;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Navigation group: the claim of Search and of the widening of a half selection.
/// </summary>
[TestClass]
[DoNotParallelize]
public class NavigationCommandTests
{
    [TestMethod]
    public void TheGroupClaimsSearchAndTheWideningOfAHalfSelection()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null);

            InteractiveClaim.Verify<NavigationCommandContributor>(rig, ["Search", "WidenHalfSelection"]);
        });
    }
}
