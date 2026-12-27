#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TombEditor.Settings;
using TombLib.Extensions.Hosting;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Wpf.Extensions;

namespace TombEditor.Features.Dialogs.ToolBarLayout;

public partial class ToolBarLayoutWindowViewModel : DialogViewModel
{
    public const string SeparatorMarker = "|";
    public string SeparatorDisplay { get; }

    private readonly ISettings _settings;
    private readonly ISettingsAnnouncer _announcer;
    private readonly ILocalizationService _localization;
    private readonly IReadOnlyList<ToolBarLayoutEntry> _universe;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    private ToolBarLayoutEntry? _selectedAvailable;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveUpCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveDownCommand))]
    private ToolBarLayoutEntry? _selectedCurrent;

    public ObservableCollection<ToolBarLayoutEntry> Available { get; } = new();
    public ObservableCollection<ToolBarLayoutEntry> Current { get; } = new();

    public ToolBarLayoutWindowViewModel(
        IEnumerable<ToolBarLayoutEntry> availableButtons,
        ISettings settings,
        ISettingsAnnouncer announcer,
        ILocalizationService? localizationService = null)
    {
        _settings = settings;
        _announcer = announcer;
        _localization = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);
        SeparatorDisplay = _localization["Separator"];

        _universe = availableButtons.ToList();

        LoadFrom(settings.Get(UiStateSettings.ToolbarButtons));
    }

    private void LoadFrom(IEnumerable<string> currentConfig)
    {
        Current.Clear();
        Available.Clear();

        var used = new HashSet<string>();

        foreach (var entry in currentConfig)
        {
            if (entry == SeparatorMarker)
                Current.Add(CreateSeparator());
            else if (_universe.FirstOrDefault(button => button.Name == entry) is { } button)
            {
                Current.Add(button);
                used.Add(entry);
            }
            else if (ExtensionCommands.IsExtensionCommand(entry))
                Current.Add(CreateMissing(entry));
        }

        // Available always exposes the separator (can be added multiple times).
        Available.Add(CreateSeparator());
        foreach (var button in _universe)
            if (!used.Contains(button.Name))
                Available.Add(button);
    }

    // The extension can run again at the next start, so its button stays where it is until the user removes it.
    private ToolBarLayoutEntry CreateMissing(string commandId)
        => new(commandId, title: _localization.Format("NotRunning", commandId[(commandId.IndexOf('.') + 1)..]), icon: ExtensionIcons.Default);

    private ToolBarLayoutEntry CreateSeparator() => new(SeparatorDisplay, isSeparator: true);

    private bool CanAdd() => SelectedAvailable is not null;

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private void Add()
    {
        if (SelectedAvailable is null)
            return;

        // Insert at current position (or end). Separator stays in Available; others move.
        int insertAt = SelectedCurrent is null ? Current.Count : Current.IndexOf(SelectedCurrent);
        if (insertAt < 0)
            insertAt = Current.Count;

        if (SelectedAvailable is { IsSeparator: true })
        {
            Current.Insert(insertAt, CreateSeparator());
            return;
        }

        Current.Insert(insertAt, SelectedAvailable);
        Available.Remove(SelectedAvailable);
    }

    private bool HasSelectedCurrent() => SelectedCurrent is not null;

    [RelayCommand(CanExecute = nameof(HasSelectedCurrent))]
    private void Remove()
    {
        if (SelectedCurrent is null)
            return;

        ToolBarLayoutEntry item = SelectedCurrent;
        Current.Remove(item);
        if (!item.IsSeparator)
            Available.Add(item);
    }

    [RelayCommand(CanExecute = nameof(HasSelectedCurrent))]
    private void MoveUp()
    {
        if (SelectedCurrent is null)
            return;
        int idx = Current.IndexOf(SelectedCurrent);
        if (idx <= 0)
            return;
        Current.Move(idx, idx - 1);
    }

    [RelayCommand(CanExecute = nameof(HasSelectedCurrent))]
    private void MoveDown()
    {
        if (SelectedCurrent is null)
            return;
        int idx = Current.IndexOf(SelectedCurrent);
        if (idx < 0 || idx >= Current.Count - 1)
            return;
        Current.Move(idx, idx + 1);
    }

    [RelayCommand]
    private void RestoreDefaults() => LoadFrom(UiStateSettings.ToolbarButtons.Default);

    [RelayCommand]
    private void Apply()
    {
        _ = _settings.SetAsync(UiStateSettings.ToolbarButtons, Current
            .Select(entry => entry.IsSeparator ? SeparatorMarker : entry.Name)
            .ToArray());
        _announcer.AnnounceApplied(false, false, true);
    }

    [RelayCommand]
    private void Ok()
    {
        Apply();
        RequestClose(true);
    }

    [RelayCommand]
    private void Cancel() => RequestClose(false);
}
