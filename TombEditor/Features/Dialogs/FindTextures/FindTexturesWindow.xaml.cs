#nullable enable

using System;
using TombLib.WPF;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.FindTextures;

public partial class FindTexturesWindow : DialogView
{
    public FindTexturesWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => WindowConfiguration.ConfigureWindow(this, Editor.Instance.Configuration, "FormFindTextures");
        Closed += OnClosed;
    }

    private void OnClosed(object? sender, EventArgs e)
        => (DataContext as FindTexturesWindowViewModel)?.Cleanup();
}
