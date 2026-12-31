#nullable enable

using System;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.Sprite;

public partial class SpriteWindow : DialogView
{
    public SpriteWindow()
    {
        InitializeComponent();
        Closed += OnClosed;
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (DataContext is SpriteWindowViewModel viewModel)
            viewModel.Detach();
    }
}
