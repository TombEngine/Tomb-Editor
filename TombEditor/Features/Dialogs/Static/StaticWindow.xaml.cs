#nullable enable

using System.Linq;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.Static;

public partial class StaticWindow : DialogView
{
    public StaticWindow()
    {
        InitializeComponent();
    }

    // The OCB field accepts digits only.
    private void OcbTextBox_PreviewTextInput(object sender, System.Windows.Input.TextCompositionEventArgs e)
        => e.Handled = !e.Text.All(char.IsDigit);
}
