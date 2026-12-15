#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SoundTool.Settings;
using System;
using System.Threading.Tasks;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Theming;

namespace SoundTool.ViewModels;

/// <summary>Edits a copy of the application preferences until applied.</summary>
public partial class OptionsViewModel : DialogViewModel
{
    [ObservableProperty] private bool _allowMultipleInstances;
    [ObservableProperty] private bool _agentBridgeEnabled;

    public OptionsViewModel(SoundToolSettings settings, ThemePickerViewModel themePicker)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(themePicker);

        Title = AppLocalization.Instance["SoundTool.Options.Options"];
        ThemePicker = themePicker;
        _allowMultipleInstances = settings.AllowMultipleInstances;
        _agentBridgeEnabled = settings.AgentBridgeEnabled;
    }

    /// <summary>Gets the picker of the color theme. Choosing a theme previews it; Apply and OK store it, and Cancel or closing the window shows the stored one again.</summary>
    public ThemePickerViewModel ThemePicker { get; }

    /// <summary>Raised when the edited values should be written to the settings (Apply or OK).</summary>
    public event EventHandler? Applied;

    /// <summary>Shows the stored theme again and stops following the theme service, whichever way the window closed.</summary>
    public override void OnClosed()
    {
        ThemePicker.Revert();
        ThemePicker.Dispose();
    }

    [RelayCommand]
    private async Task ApplyAsync()
    {
        await ThemePicker.CommitAsync();

        Applied?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task AcceptAsync()
    {
        await ApplyAsync();

        RequestClose(true);
    }

    [RelayCommand]
    private void ResetPage()
    {
        var defaults = new SoundToolSettings();
        AllowMultipleInstances = defaults.AllowMultipleInstances;
        AgentBridgeEnabled = defaults.AgentBridgeEnabled;
        ThemePicker.SelectDefault();
    }
}
