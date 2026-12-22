#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SoundTool.Settings;
using System;
using System.Threading.Tasks;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF;
using TombLib.WPF.Controls.FileTypes;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Theming;

namespace SoundTool.ViewModels;

/// <summary>Edits a copy of the application preferences until applied.</summary>
public partial class OptionsViewModel : DialogViewModel
{
    /// <summary>The index of the page of the AI agents in the list of the pages.</summary>
    public const int AgentsPageIndex = 2;

    [ObservableProperty] private bool _allowMultipleInstances;
    [ObservableProperty] private int _selectedPageIndex;

    /// <param name="settings">The preferences that the window edits a copy of.</param>
    /// <param name="themePicker">The picker of the color theme.</param>
    /// <param name="fileTypes">The page of the file types, or <see langword="null"/> for the file types of the current user.</param>
    /// <param name="agents">
    /// The page of the AI agents: the switch, the mode and what Auto allows of SoundTool in the agent settings of the suite, or <see langword="null"/> for a window without the page.
    /// </param>
    public OptionsViewModel(SoundToolSettings settings, ThemePickerViewModel themePicker, FileTypesViewModel? fileTypes = null, AgentToolOptionsViewModel? agents = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(themePicker);

        Title = AppLocalization.Instance["SoundTool.Options.Options"];
        ThemePicker = themePicker;
        FileTypes = fileTypes ?? new FileTypesViewModel(new SuiteFileTypesService(), new LocalizationService());
        _allowMultipleInstances = settings.AllowMultipleInstances;
        Agents = agents;
    }

    /// <summary>Gets the picker of the color theme. Choosing a theme previews it; Apply and OK store it, and Cancel or closing the window shows the stored one again.</summary>
    public ThemePickerViewModel ThemePicker { get; }

    /// <summary>Gets the page "File types": the program that opens each file type of the suite, and the action that gives them to this copy at once. It is not part of Apply, Cancel or the reset of the page.</summary>
    public FileTypesViewModel FileTypes { get; }

    /// <summary>
    /// Gets the page "AI agents", or <see langword="null"/> when the window has none. Apply and OK write it to the agent settings of the suite, which the other tools share.
    /// </summary>
    public AgentToolOptionsViewModel? Agents { get; }

    /// <summary>Gets a value indicating whether the window has the page of the AI agents.</summary>
    public bool HasAgents => Agents is not null;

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

    // The pages are General (0), File types (1), which has nothing to reset, and AI agents (2).
    [RelayCommand]
    private void ResetPage()
    {
        if (SelectedPageIndex == AgentsPageIndex)
        {
            Agents?.ResetToDefaults();

            return;
        }

        var defaults = new SoundToolSettings();
        AllowMultipleInstances = defaults.AllowMultipleInstances;
        ThemePicker.SelectDefault();
    }
}
