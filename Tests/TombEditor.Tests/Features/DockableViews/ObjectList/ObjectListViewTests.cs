using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Commands.Objects;
using TombEditor.Features.DockableViews.ObjectList;
using TombEditor.Navigation;
using TombEditor.Selection;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.RoomStructureUndo;
using TombLib;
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

            var group = scenario.Workspace.Selected<ObjectGroup>();
            CollectionAssert.AreEquivalent(new PositionBasedObjectInstance[] { scenario.Camera, scenario.Light }, group.ToArray());
            Assert.AreEqual(2, list.SelectedItems.Count);

            scenario.Workspace.Selection.SelectObject(scenario.Light);

            Assert.AreSame(scenario.Light, ((ObjectEntry)list.SelectedItems[0]!).Instance);
            Assert.AreEqual(1, list.SelectedItems.Count);

            scenario.Workspace.Get<ObjectSelectionCommands>().ToggleSelection(scenario.Camera);

            Assert.AreEqual(2, list.SelectedItems.Count);
            Assert.AreEqual(2, scenario.Workspace.Selected<ObjectGroup>().Count());

            list.SelectedItems.Remove(list.Items[0]);

            Assert.AreSame(scenario.Light, scenario.Workspace.Selection.Object);

            list.UnselectAll();

            Assert.IsNull(scenario.Workspace.Selection.Object);
        });

    [TestMethod]
    public void TheButtonOfThePanelDeletesEveryRow_AndTheUndoBringsThemBack()
        => Run((scenario, list) =>
        {
            list.SelectAll();
            scenario.AssertRoundTrip(() => ((ObjectListViewModel)list.DataContext).DeleteObjectsCommand.Execute(null));

            Assert.AreEqual(0, list.Items.Count);
            Assert.AreEqual(0, list.SelectedItems.Count);

            scenario.Workspace.Undo.Undo();

            Assert.AreEqual(2, list.Items.Count);
        });

    [TestMethod]
    public void AnotherRoomShowsItsRows_AndTheSelectedObjectStays()
        => Run((scenario, list) =>
        {
            list.SelectAll();
            ObjectInstance group = scenario.Workspace.Selected<ObjectInstance>();

            scenario.Workspace.Get<RoomNavigation>().SelectRoom(scenario.Room2);

            Assert.AreEqual(1, list.Items.Count);
            Assert.AreEqual(0, list.SelectedItems.Count);
            Assert.AreSame(group, scenario.Workspace.Selection.Object);

            scenario.Workspace.Get<RoomNavigation>().SelectRoom(scenario.Room1);

            Assert.AreEqual(2, list.SelectedItems.Count);
            Assert.AreSame(group, scenario.Workspace.Selection.Object);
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

    [TestMethod]
    public void APressOnTheSelectedRowSelectsItsObjectAgain()
        => Run((scenario, list) =>
        {
            ISelectionService selection = scenario.Workspace.Selection;
            var view = (ObjectListView)((FrameworkElement)list.Parent).Parent;

            using (new ShownView(view, width: 300.0, height: 220.0))
            {
                ShownView.Pump();

                ListBoxItem row = ShownView.Find<ListBoxItem>(list).First();
                ObjectInstance instance = ((ObjectEntry)row.DataContext).Instance;

                ShownView.Click(row);
                Assert.AreSame(instance, selection.Object);

                selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(1, 1, 2, 2) });
                Assert.AreEqual(LastSelectionType.Sector, selection.LastKind);

                ShownView.Click(row);
                Assert.AreSame(instance, selection.Object);
                Assert.AreEqual(LastSelectionType.SpatialObject, selection.LastKind);

                // One of several rows is selected alone, as before.
                list.SelectAll();
                ShownView.Click(row);
                Assert.AreSame(instance, selection.Object);
                Assert.AreEqual(1, list.SelectedItems.Count);

                // The list itself is no row.
                selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(1, 1, 3, 3) });
                ShownView.Click(list);
                Assert.AreEqual(LastSelectionType.Sector, selection.LastKind);
            }
        });

    private static void Run(Action<RoomStructureScenario, ListBox> test)
        => StaUiThread.Run(() =>
        {
            using var scenario = new RoomStructureScenario();

            _ = scenario.Workspace.Settings.SetAsync(InterfaceSettings.WarnBeforeDeletingObjects, false).Result;

            var view = new ObjectListView();
            TestPanels.Of(scenario.Workspace).Attach(view);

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
