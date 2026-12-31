using System.Windows;
using System.Windows.Controls;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Draws one item of an extension in the status bar: a button when it has a command, and else a text. Its data context is an <see cref="ExtensionStatusItemViewModel"/>.
/// </summary>
public partial class ExtensionStatusItemView : ContentControl
{
    private readonly ToolTip _toolTip = WrappingToolTip.Create();

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionStatusItemView"/> class.
    /// </summary>
    /// <param name="viewModel">The item.</param>
    public ExtensionStatusItemView(ExtensionStatusItemViewModel viewModel)
    {
        InitializeComponent();

        ViewModel = viewModel;
        DataContext = viewModel;
        ToolTip = _toolTip;

        // The lines depend on the state of the command, which is read when they are wanted.
        ToolTipOpening += (_, _) => _toolTip.Content = viewModel.DescribeToolTip();

        MouseLeave += (_, _) => HideReason();
        LostKeyboardFocus += (_, _) => HideReason();
    }

    /// <summary>Gets the item.</summary>
    public ExtensionStatusItemViewModel ViewModel { get; }

    private void HandleClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.Run())
            return;

        // The user learns why nothing happens, also the one who pressed a key and has no mouse on the item.
        _toolTip.Content = ViewModel.DescribeToolTip();
        _toolTip.PlacementTarget = this;
        _toolTip.IsOpen = true;
    }

    private void HideReason()
        => _toolTip.IsOpen = false;
}
