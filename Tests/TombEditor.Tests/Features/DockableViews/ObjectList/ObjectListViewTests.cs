using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Commands.Objects;
using TombEditor.Features.DockableViews.ObjectList;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.RoomStructureUndo;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.DockableViews.ObjectList;

/// <summary>
/// The list box of the object list selects in both directions: the rows that the user selects become the selection of the editor, and the selection of the editor selects its rows, without
/// one answering the other.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ObjectListViewTests
{
    [TestMethod]
    public void TheRowsOfTheListAndTheSelectionOfTheEditorFollowEachOther()
        => Run((scenario, list) =>
        {
            list.SelectAll();

            var group = (ObjectGroup)scenario.Editor.SelectedObject;
            CollectionAssert.AreEquivalent(new PositionBasedObjectInstance[] { scenario.Camera, scenario.Light }, group.ToArray());
            Assert.AreEqual(2, list.SelectedItems.Count);

            scenario.Editor.SelectedObject = scenario.Light;

            Assert.AreSame(scenario.Light, ((ObjectEntry)list.SelectedItems[0]!).Instance);
            Assert.AreEqual(1, list.SelectedItems.Count);

            scenario.Editor.Service<ObjectSelectionCommands>().ToggleSelection(scenario.Camera);

            Assert.AreEqual(2, list.SelectedItems.Count);
            Assert.AreEqual(2, ((ObjectGroup)scenario.Editor.SelectedObject).Count());

            list.SelectedItems.Remove(list.Items[0]);

            Assert.AreSame(scenario.Light, scenario.Editor.SelectedObject);

            list.UnselectAll();

            Assert.IsNull(scenario.Editor.SelectedObject);
        });

    [TestMethod]
    public void TheButtonOfThePanelDeletesEveryRow_AndTheUndoBringsThemBack()
        => Run((scenario, list) =>
        {
            list.SelectAll();
            scenario.AssertRoundTrip(() => ((ObjectListViewModel)list.DataContext).DeleteObjectsCommand.Execute(null));

            Assert.AreEqual(0, list.Items.Count);
            Assert.AreEqual(0, list.SelectedItems.Count);

            scenario.Editor.UndoManager.Undo();

            Assert.AreEqual(2, list.Items.Count);
        });

    [TestMethod]
    public void AnotherRoomShowsItsRows_AndTheSelectedObjectStays()
        => Run((scenario, list) =>
        {
            list.SelectAll();
            ObjectInstance group = scenario.Editor.SelectedObject;

            scenario.Editor.SelectRoom(scenario.Room2);

            Assert.AreEqual(1, list.Items.Count);
            Assert.AreEqual(0, list.SelectedItems.Count);
            Assert.AreSame(group, scenario.Editor.SelectedObject);

            scenario.Editor.SelectRoom(scenario.Room1);

            Assert.AreEqual(2, list.SelectedItems.Count);
            Assert.AreSame(group, scenario.Editor.SelectedObject);
        });

    [TestMethod]
    public void OnlyADoubleClickOnARowEditsTheObject()
        => Run((_, list) =>
        {
            list.SelectedIndex = 0;

            var view = (ObjectListView)((FrameworkElement)list.Parent).Parent;

            using (new ShownView(view, width: 300.0, height: 220.0))
            {
                list.Height = 30.0;
                ShownView.Pump();

                DoubleClickCheck.RowsOnly(list, ((ObjectListViewModel)list.DataContext).EditObjectCommand);
            }
        });

    private static void Run(Action<RoomStructureScenario, ListBox> test)
        => StaUiThread.Run(() =>
        {
            using var scenario = new RoomStructureScenario();

            _ = scenario.Editor.Settings.SetAsync(InterfaceSettings.WarnBeforeDeletingObjects, false).Result;

            var view = new ObjectListView();
            TestPanels.Of(scenario.Editor).Attach(view);

            // The bindings of a view get their values when the dispatcher has the time.
            view.Dispatcher.Invoke(static () => { }, DispatcherPriority.Loaded);

            try
            {
                test(scenario, (ListBox)view.FindName("ObjectsList"));
            }
            finally
            {
                view.Cleanup();
            }
        });
}
