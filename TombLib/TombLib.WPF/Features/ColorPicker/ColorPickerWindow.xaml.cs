using System;
using TombLib.WPF.Dialogs;

namespace TombLib.WPF.Features.ColorPicker;

/// <summary>The dialog that hosts the color picker of the Toolkit.</summary>
public partial class ColorPickerWindow : DialogView
{
    /// <summary>Creates the dialog.</summary>
    public ColorPickerWindow()
    {
        InitializeComponent();
    }

    private void HandlePickerCommitted(object? sender, EventArgs e)
        => (DataContext as ColorPickerViewModel)?.AcceptCommand.Execute(null);

    private void HandlePickerCanceled(object? sender, EventArgs e)
        => (DataContext as ColorPickerViewModel)?.CancelCommand.Execute(null);
}
