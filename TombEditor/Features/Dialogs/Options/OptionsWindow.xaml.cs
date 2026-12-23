#nullable enable

using System;
using TombEditor.Settings;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.Options;

public partial class OptionsWindow : DialogView
{
    public OptionsWindow()
    {
        InitializeComponent();

        // The window opens where it was closed last, at the size it had, as the other dialogs of the editor do.
        Loaded += (_, _) =>
        {
            if (DataContext is OptionsWindowViewModel model)
                SettingsWindowPlacementStore.Remember(this, model.Settings, "Options");
        };
        Closed += (_, _) => (DataContext as IDisposable)?.Dispose();
    }
}
