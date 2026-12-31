using TombLib.WPF.Dialogs;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// The window that shows how far a command of an extension is.
/// </summary>
public partial class CommandProgressWindow : DialogView
{
    /// <summary>Initializes a new instance of the <see cref="CommandProgressWindow"/> class.</summary>
    public CommandProgressWindow()
        => InitializeComponent();
}
