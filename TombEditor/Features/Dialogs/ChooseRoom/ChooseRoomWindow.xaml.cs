#nullable enable

using System.Windows.Controls;
using System.Windows.Threading;
using TombLib.WPF;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.ChooseRoom;

public partial class ChooseRoomWindow : DialogView
{
    public ChooseRoomWindow()
    {
        InitializeComponent();

        // The selected row takes the focus, so that the arrow keys go on from it; a list without a selection takes it itself.
        Loaded += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            ListBoxItem? row = null;

            if (roomList.SelectedItem is { } room)
            {
                roomList.ScrollIntoView(room);
                roomList.UpdateLayout();
                row = roomList.ItemContainerGenerator.ContainerFromItem(room) as ListBoxItem;
            }

            _ = row?.Focus() ?? roomList.Focus();
        });
    }
}
