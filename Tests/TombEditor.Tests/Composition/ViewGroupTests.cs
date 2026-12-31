using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.View;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The View command group: it declares the interactive ids of the type View and the toggle of the fly mode with the descriptor of an entry of the table, and the entries of the type View are one line each in the block
/// of the family.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ViewGroupTests
{
    [TestMethod]
    public void TheGroupDeclaresTheInteractiveIdsOfTheTypeView_AndTheFlyMode_AsInteractiveWrappersWithTheTitlesOfBefore()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null);

            string[] view = [.. CommandHandler.Commands.Where(static command => command.Type == CommandType.View).Select(static command => command.Name)];

            Assert.IsTrue(view.Length > 20, "The group holds the camera commands and the draw toggles of the View menu.");
            InteractiveClaim.Verify<ViewCommandContributor>(rig, [.. view, "ToggleFlyMode"]);
        });
    }

    [TestMethod]
    public void TheEntryOfEveryInteractiveCommandOfTheTypeIsOneLineOfTheViewBlock_AndCallsItsBody()
    {
        IReadOnlyDictionary<string, string> entries = InteractiveClaim.ReadOneLineEntries(CommandType.View, "Commands", "View", "ViewInteractiveCommands.cs");
        string[] view = [.. CommandHandler.Commands.Where(static command => command.Type == CommandType.View).Select(static command => command.Name)];

        CollectionAssert.AreEquivalent(view, entries.Keys.ToArray(), "Every command of the type is one line of the block.");
        InteractiveClaim.AssertNoStatementBodies(entries);
    }
}
