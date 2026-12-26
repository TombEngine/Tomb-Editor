#nullable enable

using System.Windows.Threading;
using TombLib.WPF;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.Sink;

public partial class SinkWindow : DialogView
{
    public SinkWindow()
    {
        InitializeComponent();

        // The number box itself takes no focus, so its text box does, with the value selected.
        Loaded += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            strengthNumericUpDown.TextBox?.Focus();
            strengthNumericUpDown.TextBox?.SelectAll();
        });
    }
}
