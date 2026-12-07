#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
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
    [ObservableProperty] private float _brightness;

    public OptionsViewModel(Configuration configuration, ThemePickerViewModel themePicker)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(themePicker);

        Title = Localizer.Instance["SoundTool.Options.Options"];
        ThemePicker = themePicker;
        _allowMultipleInstances = configuration.SoundTool_AllowMultipleInstances;
        _brightness = configuration.UI_FormColor_Brightness;
    }

    /// <summary>Gets the picker of the colour theme. Choosing a theme previews it; Apply and OK store it, and Cancel or closing the window shows the stored one again.</summary>
    public ThemePickerViewModel ThemePicker { get; }

    /// <summary>Raised when the edited values should be written to the configuration (Apply or OK).</summary>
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
        var defaults = new Configuration();
        AllowMultipleInstances = defaults.SoundTool_AllowMultipleInstances;
        Brightness = defaults.UI_FormColor_Brightness;
        ThemePicker.SelectDefault();
    }
}
