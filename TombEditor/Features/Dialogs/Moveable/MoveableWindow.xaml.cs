using System;
#nullable enable

using System.Linq;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using TombEditor.Settings;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.Moveable;

public partial class MoveableWindow : DialogView
{
    public MoveableWindow()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            SettingsWindowPlacementStore.Remember(this, Editor.Instance.Settings, "Moveable");

            // The OCB text is selected when the window opens.
            Dispatcher.BeginInvoke(new Action(() =>
            {
                ocbBox.Focus();
                ocbBox.SelectAll();
            }), DispatcherPriority.ApplicationIdle);
        };
    }

    // The OCB field accepts digits, plus a minus sign only as the first character.
    private void OcbTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (sender is not TextBox textBox)
            return;

        string remaining = textBox.Text.Remove(textBox.SelectionStart, textBox.SelectionLength);

        e.Handled = !e.Text.All(character => char.IsDigit(character)
            || character == '-' && textBox.SelectionStart == 0 && !remaining.Contains('-'));
    }
}
