#nullable enable

using System;
using System.Windows;
using TombEditor.Settings;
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

    private void OnLoaded(object sender, RoutedEventArgs e) => SettingsWindowPlacementStore.Remember(this, Editor.Instance.Settings, "Sprite");

    private void OnClosed(object? sender, EventArgs e)
    {
        if (DataContext is SpriteWindowViewModel viewModel)
            viewModel.Detach();
    }
}
