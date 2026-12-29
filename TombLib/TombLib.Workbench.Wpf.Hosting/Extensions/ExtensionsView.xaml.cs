using System.Windows.Controls;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// The page "Extensions" of the options (<see cref="ExtensionsViewModel"/>).
/// </summary>
public partial class ExtensionsView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionsView"/> class.
    /// </summary>
    public ExtensionsView()
    {
        InitializeComponent();

        Loaded += (_, _) => (DataContext as ExtensionsViewModel)?.BeginFollow();
        Unloaded += (_, _) => (DataContext as ExtensionsViewModel)?.EndFollow();
    }
}
