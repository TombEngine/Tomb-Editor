using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using TestSupport;
using WadTool.Features.Dialogs.AnimCommandsEditor;
using WadTool.Features.Dialogs.StateChangesEditor;

namespace WadTool.Tests;

/// <summary>Checks that the tool windows of the Animation Editor use the DarkUI styles for their icon buttons and their muted text.</summary>
[TestClass]
[DoNotParallelize]
public class ToolWindowStyleTests
{
    [TestMethod]
    public void AnimCommandsSideButtonsAreIconOnlyButtons()
    {
        // The six buttons beside the list, and the search and play buttons of the sound in the editor of a command.
        StaUiThread.Run(() => AssertSideButtons(new AnimCommandsEditorWindow(), expectedCount: 8));
    }

    [TestMethod]
    public void StateChangesSideButtonsAreIconOnlyButtons()
    {
        StaUiThread.Run(() => AssertSideButtons(new StateChangesEditorWindow(), expectedCount: 5));
    }

    [TestMethod]
    public void StateChangesAnnouncementIsMutedText()
    {
        StaUiThread.Run(() =>
        {
            var announcement = LogicalTree.Descendants(new StateChangesEditorWindow()).OfType<TextBlock>().Single();

            Assert.AreSame(Application.Current.FindResource("MutedText"), announcement.Style);
        });
    }

    private static void AssertSideButtons(FrameworkElement view, int expectedCount)
    {
        var iconStyle = Application.Current.FindResource("ButtonWithIconOnly");
        var sideButtons = LogicalTree.Descendants(view).OfType<Button>().Where(button => button.Width == 24.0).ToList();

        Assert.AreEqual(expectedCount, sideButtons.Count);

        foreach (var button in sideButtons)
            Assert.AreSame(iconStyle, button.Style);
    }
}
