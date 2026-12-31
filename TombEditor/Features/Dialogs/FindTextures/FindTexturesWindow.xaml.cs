#nullable enable

using System;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.FindTextures;

public partial class FindTexturesWindow : DialogView
{
    public FindTexturesWindow()
    {
        InitializeComponent();
        Closed += OnClosed;
    }

    private void OnClosed(object? sender, EventArgs e)
        => (DataContext as FindTexturesWindowViewModel)?.Cleanup();
}
