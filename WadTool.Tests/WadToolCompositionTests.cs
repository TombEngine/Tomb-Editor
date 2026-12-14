using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TestSupport;
using TombLib.Wad;
using TombLib.Workbench.Keys;
using WadTool.Commands;
using WadTool.Services;

namespace WadTool.Tests;

/// <summary>The composition root of WadTool: what the container resolves, with fakes for the dialogs.</summary>
[TestClass]
[DoNotParallelize]
public class WadToolCompositionTests
{
    [TestMethod]
    public void TheToolObjectIsOneInstanceThatTheNarrowInterfacesShare()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            var tool = host.Tool;

            Assert.AreSame(tool, host.Provider.GetRequiredService<WadToolClass>());
            Assert.AreSame(tool, host.Provider.GetRequiredService<IWadDocument>());
            Assert.AreSame(tool, host.Provider.GetRequiredService<IWadSelection>());
            Assert.AreSame(host.Session.Configuration, tool.Configuration, "The tool works on the live configuration of the session.");
            Assert.AreSame(host.Session, tool.Settings);
        });
    }

    [TestMethod]
    public void TheKeysOfTheObjectsUseTheProbeOfTheDestinationTree()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            Assert.IsInstanceOfType(host.Provider.GetRequiredService<IEditorFocusProbe>(), typeof(WadTreeFocus), "The stock probe would take its place if it were registered first, and Delete would never fire.");
        });
    }

    [TestMethod]
    public void TheDialogsOfATestReplaceTheOnesOfTheProgram()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            Assert.AreSame(host.Dialogs, host.Provider.GetRequiredService<IWadToolDialogs>());
            Assert.IsNotNull(host.Provider.GetRequiredService<WadToolWindowSlot>());
            Assert.IsNotNull(host.Host, "The command host of the workbench is there.");
        });
    }

    [TestMethod]
    public void TheSelectionIsWhatTheTreesReport_AndTheDocumentFollowsTheTool()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            var tool = host.Tool;
            var selection = host.Provider.GetRequiredService<IWadSelection>();
            var document = host.Provider.GetRequiredService<IWadDocument>();
            var events = 0;

            document.EditorEventRaised += _ => events++;

            Assert.AreEqual(0, selection.GetSelectedObjects(WadArea.Destination).Count);
            Assert.IsNull(document.DestinationWad);

            tool.SetSelectedObjects(WadArea.Destination, [new WadMoveableId(7)]);
            tool.SetSelectedObjects(WadArea.Source, [new WadStaticId(3), new WadStaticId(4)]);

            Assert.AreEqual(1, selection.GetSelectedObjects(WadArea.Destination).Count);
            Assert.AreEqual(2, selection.GetSelectedObjects(WadArea.Source).Count);
            Assert.AreEqual(2, events, "Each report of a tree is an event, which the availability of the commands follows.");

            Assert.IsFalse(document.HasUnsavedChanges);
            tool.ToggleUnsavedChanges();
            Assert.IsTrue(document.HasUnsavedChanges);
        });
    }
}
