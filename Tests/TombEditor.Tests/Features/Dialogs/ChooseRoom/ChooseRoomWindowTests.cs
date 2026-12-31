using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using TestSupport;
using TombEditor.Features.Dialogs.ChooseRoom;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;

namespace TombEditor.Tests.Features.Dialogs.ChooseRoom;

/// <summary>The list of the window that asks for a room.</summary>
[TestClass]
[DoNotParallelize]
public class ChooseRoomWindowTests
{
    [TestMethod]
    public void ADoubleClickConfirmsOnARoomOnly()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();
            var viewModel = new ChooseRoomWindowViewModel("Pick", rig.Workspace.Level.ExistingRooms);

            viewModel.SelectedRoom = viewModel.Rooms[0];

            var view = new ChooseRoomWindow();

            using (new ShownView(view, viewModel, 300.0, 170.0))
            {
                var list = (ListBox)view.FindName("roomList");
                ScrollBar bar = ShownView.Find<ScrollBar>(list).First(static bar => bar.Orientation == Orientation.Vertical);

                ShownView.Click(ShownView.Find<RepeatButton>(bar).FirstOrDefault() ?? (UIElement)bar, clicks: 2);

                Assert.IsNull(viewModel.DialogResult, "The scroll bar is no room.");

                ShownView.Click(ShownView.Find<ListBoxItem>(list).First(), clicks: 2);

                Assert.AreEqual(true, viewModel.DialogResult);
            }
        });

    /// <summary>The rooms that a new portal can lead to are asked for without one that is selected already.</summary>
    [TestMethod]
    public void WithoutASelectedRoomTheListTakesTheFocus()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();
            var viewModel = new ChooseRoomWindowViewModel("Pick", rig.Workspace.Level.ExistingRooms);
            var view = new ChooseRoomWindow();

            using (new ShownView(view, viewModel, 300.0, 170.0))
            {
                var list = (ListBox)view.FindName("roomList");

                Assert.IsTrue(list.IsKeyboardFocusWithin);
                Assert.IsNull(viewModel.SelectedRoom, "The user chooses, not the window.");
            }
        });

    [TestMethod]
    public void TheRowOfTheSelectedRoomTakesTheFocus()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();
            var viewModel = new ChooseRoomWindowViewModel("Pick", rig.Workspace.Level.ExistingRooms);

            viewModel.SelectedRoom = viewModel.Rooms[^1];

            var view = new ChooseRoomWindow();

            using (new ShownView(view, viewModel, 300.0, 170.0))
            {
                Assert.AreSame(viewModel.Rooms[^1], (Keyboard.FocusedElement as ListBoxItem)?.DataContext);
            }
        });
}
