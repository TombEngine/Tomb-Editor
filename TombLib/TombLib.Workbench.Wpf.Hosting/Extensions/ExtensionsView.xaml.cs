using System;
using System.Windows.Controls;
using System.Windows.Threading;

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

        Loaded += (_, _) => Begin();
        Unloaded += (_, _) => (DataContext as ExtensionsViewModel)?.EndFollow();
    }

    private void Begin()
    {
        (DataContext as ExtensionsViewModel)?.BeginFollow();

        // A page that is in its window from the start is loaded before the window becomes modal.
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            if (IsLoaded)
                (DataContext as ExtensionsViewModel)?.JoinRunningButtons();
        }));
    }
}
