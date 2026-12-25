#nullable enable

using System;
using System.Windows;
using TombLib.WPF.Dialogs;
using WadTool.Controls;

namespace WadTool.Features.Dialogs.ResizeModel;

/// <summary>The window of <see cref="ResizeModelWindowViewModel"/>.</summary>
public partial class ResizeModelWindow : DialogView
{
    /// <summary>Initializes a new instance of the <see cref="ResizeModelWindow"/> class.</summary>
    public ResizeModelWindow()
    {
        InitializeComponent();
        TombLib.WPF.Input.TypedNumber.CommitWithoutKeyboard(this);

        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is not ResizeModelWindowViewModel { Preview: { } preview } viewModel || preview.GetScreenBounds() is null)
                return;

            WindowStartupLocation = WindowStartupLocation.Manual;
            viewModel.Opened += PlaceBesideView;
        };
    }

    // The base class has given the window its size by now. The view model lives as long as the window.
    private void PlaceBesideView(object? sender, EventArgs e)
    {
        if (HostWindow is { } window && (sender as ResizeModelWindowViewModel)?.Preview?.GetScreenBounds() is { } view)
            WindowBesideView.Place(window, view);
    }
}
