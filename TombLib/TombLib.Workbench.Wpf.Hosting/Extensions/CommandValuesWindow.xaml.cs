using TombLib.WPF.Dialogs;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// The window that asks for the values of a command of an extension.
/// </summary>
public partial class CommandValuesWindow : DialogView
{
    /// <summary>Initializes a new instance of the <see cref="CommandValuesWindow"/> class.</summary>
    public CommandValuesWindow()
        => InitializeComponent();
}
