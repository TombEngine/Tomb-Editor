using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Features.DockableViews.TriggerList;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.DockableViews.TriggerList;

[TestClass]
[DoNotParallelize]
public sealed class TriggerListViewTests
{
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
