#nullable enable

using System;
using System.Windows;
using TombLib.WPF;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.Sprite;

public partial class SpriteWindow : DialogView
{
    public SpriteWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => WindowConfiguration.ConfigureWindow(this, Editor.Instance.Configuration, "FormSprite");

    private void OnClosed(object? sender, EventArgs e)
    {
        if (DataContext is SpriteWindowViewModel viewModel)
            viewModel.Detach();
    }
}
