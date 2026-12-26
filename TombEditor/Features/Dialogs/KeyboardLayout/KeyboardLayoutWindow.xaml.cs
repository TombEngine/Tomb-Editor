using System.Windows;
using System.Windows.Input;
using TombLib.Input;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Input;

namespace TombEditor.Features.Dialogs.KeyboardLayout;

public partial class KeyboardLayoutWindow : DialogView
{
    public KeyboardLayoutWindow()
    {
        InitializeComponent();
        PreviewKeyDown += OnPreviewKeyDown;
        PreviewKeyUp += OnPreviewKeyUp;
    }

    private KeyboardLayoutWindowViewModel? Vm => DataContext as KeyboardLayoutWindowViewModel;

    /// <summary>Double-click on a data row (not on headers, scroll bars or buttons) starts listening for a replacing hotkey.</summary>
    private void HotkeysGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        for (var source = e.OriginalSource as DependencyObject; source is not null; source = source is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D ? System.Windows.Media.VisualTreeHelper.GetParent(source) : System.Windows.LogicalTreeHelper.GetParent(source))
        {
            if (source is not System.Windows.Controls.DataGridRow)
                continue;

            if (Vm?.ShownRows.SelectedItem is { } row)
                Vm.StartListeningReplaceCommand.Execute(row);

            return;
        }
    }

    // A found or newly selected row is scrolled into view.
    private void HotkeysGrid_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (sender is System.Windows.Controls.DataGrid { SelectedItem: { } selected } grid)
            grid.ScrollIntoView(selected);
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Vm is not { IsListening: true } vm)
        {
            // The Delete key of the search box belongs to its text, and a command that the search hides keeps its keys.
            if (e.Key == Key.Delete && !KeyboardInput.IsEditingText(e.OriginalSource as DependencyObject) && Vm?.ShownRows.SelectedItem is { } row)
                Vm.DeleteHotkeysCommand.Execute(row);

            return;
        }

        // With Alt held WPF reports Key.System and carries the real key in SystemKey (likewise for IME and dead keys).
        var pressedKey = e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed => e.ImeProcessedKey,
            Key.DeadCharProcessed => e.DeadCharProcessedKey,
            _ => e.Key
        };

        var keyCode = (EditorKey)KeyInterop.VirtualKeyFromKey(pressedKey);
        var modifiers = EditorKey.None;

        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
            modifiers |= EditorKey.Control;

        if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
            modifiers |= EditorKey.Shift;

        if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0)
            modifiers |= EditorKey.Alt;

        vm.OnListenKeyDown(keyCode | modifiers);
        e.Handled = true;
    }

    private void OnPreviewKeyUp(object sender, KeyEventArgs e)
    {
        if (Vm is { IsListening: true } vm)
        {
            vm.OnListenKeyUp();
            e.Handled = true;
        }
    }
}
