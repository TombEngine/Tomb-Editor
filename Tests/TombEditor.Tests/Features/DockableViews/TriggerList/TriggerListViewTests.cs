using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Features.DockableViews.TriggerList;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.RoomStructureUndo;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.DockableViews.TriggerList;

/// <summary>The list box of the trigger list.</summary>
[TestClass]
[DoNotParallelize]
public class TriggerListViewTests
{
    [TestMethod]
    public void OnlyADoubleClickOnARowEditsTheTrigger()
        => StaUiThread.Run(() =>
        {
            using var scenario = new RoomStructureScenario();
            var area = new RectangleInt2(8, 8, 11, 10);

            for (int count = 0; count < 20; count++)
                _ = scenario.Room1.AddObject(scenario.Level, new TriggerInstance(area) { TargetType = TriggerTargetType.Camera, Target = scenario.Camera });

            scenario.Editor.SelectRoom(scenario.Room1);

            var view = new TriggerListView();
            TestPanels.Of(scenario.Editor).Attach(view);

            try
            {
                using (new ShownView(view, width: 300.0, height: 220.0))
                {
                    // The list follows the selected sectors.
                    scenario.Editor.SelectedSectors = new SectorSelection { Region = area };
                    scenario.Editor.SelectedObject = scenario.TriggerInRoom1;
                    ShownView.Pump();

                    var list = (ListBox)view.FindName("TriggersList");

                    DoubleClickCheck.RowsOnly(list, ((TriggerListViewModel)list.DataContext).EditTriggerCommand);
                }
            }
            finally
            {
                view.Cleanup();
            }
        });

    [TestMethod]
    public void TheListScrollsToTheTriggerThatIsSelectedElsewhere()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var editor = rig.Editor;
            var room = new Room(editor.Level, 6, 6, System.Numerics.Vector3.One);
            editor.Level.Rooms[Array.IndexOf(editor.Level.Rooms, null)] = room;
            TriggerInstance[] triggers = [.. Enumerable.Range(0, 60).Select(static _ => new TriggerInstance(new RectangleInt2(1, 1, 1, 1)))];

            foreach (TriggerInstance trigger in triggers)
                room.AddObject(editor.Level, trigger);

            var view = new TriggerListView();
            TestPanels.Of(editor).Attach(view);
            var window = new Window { Content = view, Width = 300, Height = 220, ShowActivated = false };

            window.Show();

            try
            {
                editor.SelectRoom(room);
                editor.SelectedSectors = new SectorSelection { Start = new VectorInt2(1, 1), End = new VectorInt2(1, 1) };
                SurfaceRig.Pump();

                var list = (ListBox)view.FindName("TriggersList");
                Assert.AreEqual(triggers.Length, list.Items.Count);

                foreach (TriggerInstance trigger in new[] { triggers[^1], triggers[0], triggers[30] })
                {
                    editor.SelectedObject = trigger;
                    SurfaceRig.Pump();
                    list.UpdateLayout();

                    Assert.AreSame(trigger, ((TriggerEntry)list.SelectedItem).Trigger);
                    var row = list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem) as ListBoxItem;
                    Assert.IsNotNull(row, "The row is in view.");
                    Rect bounds = row.TransformToAncestor(list).TransformBounds(new Rect(row.RenderSize));
                    Assert.IsTrue(bounds.Top >= -1 && bounds.Bottom <= list.ActualHeight + 1, $"{bounds} is in the list of {list.ActualHeight}.");
                }
            }
            finally
            {
                window.Close();
                view.Cleanup();
            }
        });
}
