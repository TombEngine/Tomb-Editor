using System.Windows;
using System.Windows.Input;
using TestSupport;
using TombEditor.Features.DockableViews.SectorOptionsPanel;
using TombEditor.Navigation;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.DockableViews.SectorOptions;

[TestClass]
[DoNotParallelize]
public sealed class Panel2DGridTests
{
    [TestMethod]
    public void EveryRightClickGoesToTheNextTriggerHoweverFastItComes()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var workspace = rig.Workspace;
            var room = new Room(workspace.Level, 6, 6, System.Numerics.Vector3.One);
            workspace.Level.Rooms[Array.IndexOf(workspace.Level.Rooms, null)] = room;
            TriggerInstance[] triggers = [new(new RectangleInt2(0, 0, 5, 5)), new(new RectangleInt2(0, 0, 5, 5)), new(new RectangleInt2(0, 0, 5, 5))];

            foreach (TriggerInstance trigger in triggers)
                room.AddObject(workspace.Level, trigger);

            workspace.Get<RoomNavigation>().SelectRoom(room);
            workspace.Selection.SelectObject(null);

            var grid = new Panel2DGrid();
            TestPanels.Of(workspace).Attach(grid);
            var window = new Window { Content = grid, Width = 300, Height = 300, ShowActivated = false, WindowStyle = WindowStyle.None };

            window.Show();
            SurfaceRig.Pump();

            try
            {
                var seen = new List<ObjectInstance>();

                for (int i = 0; i < 4; i++)
                {
                    WindowMouse.Click(grid, new Point(grid.ActualWidth / 2, grid.ActualHeight / 2), right: true);
                    seen.Add(workspace.Selected<ObjectInstance>());
                    Assert.IsNull(Mouse.Captured, "The next click is for the grid.");
                }

                CollectionAssert.AreEqual(new ObjectInstance[] { triggers[0], triggers[1], triggers[2], triggers[0] }, seen);
            }
            finally
            {
                window.Close();
                grid.Dispose();
            }
        });
}
