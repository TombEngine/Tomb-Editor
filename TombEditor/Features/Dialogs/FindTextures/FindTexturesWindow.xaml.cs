#nullable enable

using System;
using TombEditor.Settings;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.FindTextures;

public partial class FindTexturesWindow : DialogView
{
    public FindTexturesWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => SettingsWindowPlacementStore.Remember(this, Editor.Instance.Settings, "FindTextures");
        Closed += OnClosed;
    }

    private void OnClosed(object? sender, EventArgs e)
        => (DataContext as FindTexturesWindowViewModel)?.Cleanup();
}
