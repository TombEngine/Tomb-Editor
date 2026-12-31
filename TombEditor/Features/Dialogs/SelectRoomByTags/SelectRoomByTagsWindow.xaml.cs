#nullable enable

using System.Windows.Threading;
using TombLib.WPF;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.SelectRoomByTags;

public partial class SelectRoomByTagsWindow : DialogView
{
    public SelectRoomByTagsWindow()
    {
        InitializeComponent();

        // The tags box itself takes the focus without a caret, so its text box does, with the text selected.
        Loaded += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            tagsBox.InputTextBox?.Focus();
            tagsBox.InputTextBox?.SelectAll();
        });
    }
}
