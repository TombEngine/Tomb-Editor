#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SoundTool.Settings;
using System;
using System.Threading.Tasks;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.WPF;
using TombLib.WPF.Controls.FileTypes;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Theming;

namespace SoundTool.ViewModels;

/// <summary>Edits a copy of the application preferences until applied.</summary>
public partial class OptionsViewModel : DialogViewModel
{
    private const int ExtensionsPageIndex = 2;

    [ObservableProperty] private bool _allowMultipleInstances;
    [ObservableProperty] private int _selectedPageIndex;

    /// <param name="settings">The preferences that the window edits a copy of.</param>
    /// <param name="themePicker">The picker of the color theme.</param>
    /// <param name="fileTypes">The page of the file types, or <see langword="null"/> for the file types of the current user.</param>
    /// <param name="extensions">The page of the extensions, or <see langword="null"/> for none.</param>
    public OptionsViewModel(SoundToolSettings settings, ThemePickerViewModel themePicker, FileTypesViewModel? fileTypes = null, ExtensionsViewModel? extensions = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(themePicker);

        Title = AppLocalization.Instance["SoundTool.Options.Options"];
        ThemePicker = themePicker;
        FileTypes = fileTypes ?? new FileTypesViewModel(new SuiteFileTypesService(), new LocalizationService());
        _allowMultipleInstances = settings.AllowMultipleInstances;

        Extensions = extensions;
        Extensions?.Options.Show(settings.ExtensionOptions);
    }

    /// <summary>Gets the picker of the color theme. Choosing a theme previews it; Apply and OK store it, and Cancel or closing the window shows the stored one again.</summary>
    public ThemePickerViewModel ThemePicker { get; }

    /// <summary>Gets the page "File types": the program that opens each file type of the suite, and the action that gives them to this copy at once. It is not part of Apply, Cancel or the reset of the page.</summary>
    public FileTypesViewModel FileTypes { get; }

    /// <summary>Gets the page "Extensions", or <see langword="null"/> for none; Apply and OK store its switches and options.</summary>
    public ExtensionsViewModel? Extensions { get; }

    /// <summary>Raised when the edited values should be written to the settings (Apply or OK).</summary>
    public event EventHandler? Applied;

    /// <summary>
    /// Puts the edited values into the settings. The theme is not among them, because the picker stores it.
    /// </summary>
    /// <param name="current">The settings as they are stored now.</param>
    /// <returns>The settings to store.</returns>
    public SoundToolSettings WriteTo(SoundToolSettings current)
        => current with
        {
            AllowMultipleInstances = AllowMultipleInstances,
            ExtensionsTurnedOn = Extensions?.GetTurnedOn(current.ExtensionsTurnedOn) ?? current.ExtensionsTurnedOn,
            ExtensionsHiddenInStatusBar = Extensions?.GetHiddenStatusItems(current.ExtensionsHiddenInStatusBar) ?? current.ExtensionsHiddenInStatusBar,
            ExtensionOptions = Extensions?.Options.Collect(current.ExtensionOptions) ?? current.ExtensionOptions
        };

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

    // The button is off on the page of the file types, which has nothing to reset. On the page of the extensions it resets their options, and none is turned off.
    [RelayCommand]
    private void ResetPage()
    {
        var defaults = new SoundToolSettings();

        if (SelectedPageIndex == ExtensionsPageIndex)
        {
            Extensions?.Options.Show(defaults.ExtensionOptions);

            return;
        }

        AllowMultipleInstances = defaults.AllowMultipleInstances;
        ThemePicker.SelectDefault();
    }
}
