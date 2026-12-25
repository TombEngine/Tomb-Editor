using System.Windows.Controls;
using System.Windows.Media;
using TestSupport;
using TombEditor.Features.DockableViews.SectorOptionsPanel;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Theming;
using TombEditor.Tests.Undo;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.DockableViews.SectorOptions;

/// <summary>The tooltips of the diagonal buttons and of the plain Floor and Ceiling buttons name what the buttons act on: the selected ghost block when it was selected last, and the sectors otherwise.</summary>
[TestClass]
[DoNotParallelize]
public class SectorOptionsViewTests
{
    [TestMethod]
    public void TheTooltipsOfTheDiagonalAndThePlainButtonsNameTheirTarget()
    {
        StaUiThread.Run(static () =>
        {
            DarkUiTestApplication.Install(System.Windows.Application.Current);
            using var services = new DialogServiceScope();
            Editor? previous = Editor.Instance;
            using var editor = UndoTestSupport.CreateEditor();
            Editor.Instance = editor;

            try
            {
                var view = new SectorOptionsView();
                TestPanels.Of(editor).Attach(view);
                view.Measure(new System.Windows.Size(300, 300));
                view.Arrange(new System.Windows.Rect(0, 0, 300, 300));
                view.UpdateLayout();
                var panel = (SectorOptionsViewModel)view.DataContext;
                var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(4, 4) };
                editor.Level.Rooms[0].AddObject(editor.Level, ghostBlock);

                string[] Tooltips(object target)
                {
                    if (target is GhostBlockInstance selected)
                        editor.SelectedObject = selected;
                    else
                        editor.SelectedSectors = new SectorSelection { Region = new SectorRegion(new RectangleInt2(2, 2, 2, 2)) };

                    // As the mouse does it when it comes to the buttons.
                    panel.UpdateGhostBlockTargetCommand.Execute(null);

                    return [.. Descendants(view).OfType<Button>().Where(button => button.Command == panel.SetFloorCommand || button.Command == panel.SetCeilingCommand
                        || button.Command == panel.FloorStepCommand || button.Command == panel.CeilingStepCommand || button.Command == panel.DiagonalWallCommand)
                        .Select(static button => (string)button.ToolTip)];
                }

                string[] ofSectors = Tooltips(editor);
                string[] ofGhostBlock = Tooltips(ghostBlock);

                Assert.AreEqual(5, ofSectors.Length);
                StringAssert.StartsWith(ofSectors[0], "Set floor");
                StringAssert.StartsWith(ofSectors[1], "Set ceiling");
                StringAssert.StartsWith(ofSectors[2], "Set or rotate diagonal floor step");
                StringAssert.StartsWith(ofGhostBlock[0], "Remove the diagonal step or wall from the floor of the selected ghost block");
                StringAssert.StartsWith(ofGhostBlock[1], "Remove the diagonal step or wall from the ceiling of the selected ghost block");
                StringAssert.StartsWith(ofGhostBlock[2], "Set or rotate the diagonal floor step of the selected ghost block");
                StringAssert.StartsWith(ofGhostBlock[3], "Set or rotate the diagonal ceiling step of the selected ghost block");
                StringAssert.StartsWith(ofGhostBlock[4], "Set or rotate the diagonal wall of the selected ghost block");
                CollectionAssert.AreEqual(ofSectors, Tooltips(editor), "The sectors were selected last again.");

                view.Cleanup();
            }
            finally
            {
                Editor.Instance = previous;
            }
        });
    }

    private static IEnumerable<System.Windows.DependencyObject> Descendants(System.Windows.DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            System.Windows.DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            yield return child;

            foreach (System.Windows.DependencyObject descendant in Descendants(child))
                yield return descendant;
        }
    }
}
