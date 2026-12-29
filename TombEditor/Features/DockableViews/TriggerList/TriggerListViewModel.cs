#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TombEditor.Commands.Objects;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Workbench.Settings;
using TombLib.WPF;

namespace TombEditor.Features.DockableViews.TriggerList;

public sealed record TriggerEntry(TriggerInstance Trigger, string Text, bool IsSetupTrigger);

internal partial class TriggerListViewModel : ObservableObject
{
    /// <summary>The title in an engine without volumes, where all triggers are of this kind.</summary>
    public const string DefaultTitle = "Triggers";

    private readonly ViewMessages _messages;
    private readonly ILevelSessionHost _sessions;
    private readonly ICurrent<ISelectionService> _selection;
    private readonly ICurrent<ObjectDeletionCommands> _deletion;
    private readonly ISettings _settings;
    private readonly ISectorColoring _coloring;
    private readonly IPanelActions _actions;
    private bool _suppressEditorSync;
    private bool _disposed;

    public ObservableCollection<TriggerEntry> Triggers { get; } = new();

    /// <summary>Gets or sets all triggers highlighted in the list (the list allows multi-selection).</summary>
    public IReadOnlyList<TriggerEntry> SelectedItems { get; set; } = [];

    private TriggerEntry? _selectedItem;
    public TriggerEntry? SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (!SetProperty(ref _selectedItem, value))
                return;

            ((RelayCommand)EditTriggerCommand).NotifyCanExecuteChanged();
            ((RelayCommand)DeleteTriggersCommand).NotifyCanExecuteChanged();

            if (!_suppressEditorSync)
                SelectTrigger();
        }
    }

    private string _title = DefaultTitle;
    public string Title
    {
        get => _title;
        private set => SetProperty(ref _title, value);
    }

    public ICommand AddTriggerCommand { get; }
    public ICommand EditTriggerCommand { get; }
    public ICommand DeleteTriggersCommand { get; }

    /// <summary>Initializes a new instance of the <see cref="TriggerListViewModel"/> class, which shows the triggers of the selected sectors until <see cref="Cleanup"/>.</summary>
    /// <param name="messages">The messages of the services.</param>
    /// <param name="sessions">Holds the open level.</param>
    /// <param name="selection">The selection of the user.</param>
    /// <param name="deletion">Deletes objects after a question.</param>
    /// <param name="settings">The settings of the editor.</param>
    /// <param name="coloring">The coloring of the sectors.</param>
    /// <param name="actions">Gives the commands and opens the window of a trigger.</param>
    public TriggerListViewModel(
        ViewMessages messages,
        ILevelSessionHost sessions,
        ICurrent<ISelectionService> selection,
        ICurrent<ObjectDeletionCommands> deletion,
        ISettings settings,
        ISectorColoring coloring,
        IPanelActions actions)
    {
        _messages = messages;
        _sessions = sessions;
        _selection = selection;
        _deletion = deletion;
        _settings = settings;
        _coloring = coloring;
        _actions = actions;

        messages.For(this)
            .On<LevelOpenedMessage>(static (panel, _) => panel.ShowTitle())
            .On<GameVersionChangedMessage>(static (panel, _) => panel.ShowTitle())
            .On<SectorSelectionChangedMessage>(static (panel, _) => panel.ShowTriggers())
            .On<RoomSelectionChangedMessage>(static (panel, change) => panel.OnRoomSelectionChanged(change))
            .On<RoomSectorPropertiesChangedMessage>(static (panel, _) => panel.ShowTriggers())
            .On<ObjectSelectionChangedMessage>(static (panel, _) => panel.SyncSelection())
            .On<ObjectChangedMessage>(static (panel, change) => panel.OnObjectChanged(change));

        AddTriggerCommand = actions.GetCommand("AddTrigger");

        EditTriggerCommand = new RelayCommand(EditSelected, () => SelectedItem is not null);
        DeleteTriggersCommand = new RelayCommand(DeleteSelected, () => SelectedItem is not null || SelectedItems.Count > 0);
    }

    [RelayCommand]
    private void SetSectorColoringInfoPriority(SectorColoringType type)
    {
        if (!_settings.Get(InterfaceSettings.AutoSwitchSectorColoringInfo))
            return;

        _coloring.SetPriority(type);
    }

    public void Cleanup()
    {
        if (_disposed)
            return;
        _disposed = true;
        _messages.Stop(this);
    }

    /// <summary>Shows the title of the panel for the engine of the open level. The panel calls it when it listens to the changes of the title.</summary>
    public void ShowTitle()
        => Title = _sessions.Current?.Level.Settings.Engine.Objects.HasVolumes == true ? "Classic Triggers" : DefaultTitle;

    private void OnRoomSelectionChanged(RoomSelectionChangedMessage change)
    {
        if (change.IsOtherRoom)
            ShowTriggers();
    }

    private void OnObjectChanged(ObjectChangedMessage change)
    {
        if (change.Object is TriggerInstance && change.Object.Room == _selection.Value.Room)
            ShowTriggers();
    }

    private void ShowTriggers()
    {
        RefreshList();
        SyncSelection();
    }

    private void RefreshList()
    {
        Triggers.Clear();

        ISelectionService selection = _selection.Value;

        if (!selection.Sectors.Valid || selection.Room is not { } room)
            return;

        SectorRegion region = selection.Sectors.Region;
        RectangleInt2 area = region.Bounds;
        var origin = new VectorInt2(-1);
        var collected = new List<TriggerInstance>();
        bool noSort = true;

        for (int x = area.X0; x <= area.X1; x++)
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (!region.Contains(x, z))
                    continue;

                foreach (var trigger in room.GetSectorTry(x, z)?.Triggers ?? new List<TriggerInstance>())
                {
                    if (collected.Contains(trigger))
                        continue;

                    // First sector contributing triggers becomes the sort origin; anything from
                    // a different "first sector" means overlapping triggers - drop sorting then.
                    if (origin.X < 0) origin = new VectorInt2(x, origin.Y);
                    if (origin.Y < 0) origin = new VectorInt2(origin.X, z);
                    noSort = origin.X != x || origin.Y != z;
                    collected.Add(trigger);
                }
            }

        if (collected.Count == 1)
            noSort = true;

        if (collected.Count == 0)
            return;

        if (!noSort)
            TriggerInstance.SortTriggerList(ref collected);

        for (int i = 0; i < collected.Count; i++)
            Triggers.Add(new TriggerEntry(collected[i], collected[i].ToShortString(), !noSort && i == 0));
    }

    private void SyncSelection()
    {
        _suppressEditorSync = true;
        try
        {
            if (_selection.Value.Object is TriggerInstance trigger)
                SelectedItem = Triggers.FirstOrDefault(t => t.Trigger == trigger);
            else
                SelectedItem = null;
        }
        finally
        {
            _suppressEditorSync = false;
        }
    }

    private void EditSelected()
    {
        if (SelectedItem?.Trigger is { } trigger)
            _actions.EditObject(trigger, WPFUtils.GetWindowOwner());
    }

    private void DeleteSelected()
    {
        if (_selection.Value.Room is null)
            return;

        var triggers = SelectedItems.Count > 0 ? SelectedItems.Select(item => item.Trigger) : [SelectedItem?.Trigger];
        var toRemove = triggers.OfType<ObjectInstance>().ToList();
        if (toRemove.Count > 0)
            _deletion.Value.Delete(toRemove, WPFUtils.GetWindowOwner());
    }

    /// <summary>Selects the trigger of the selected row in the editor. It is then what was selected last, also when it was selected before.</summary>
    public void SelectTrigger()
    {
        if (SelectedItem?.Trigger is { } trigger)
            _selection.Value.SelectObject(trigger);
    }

    /// <summary>Re-evaluates the delete command after the list selection changed.</summary>
    public void NotifySelectionChanged() => ((RelayCommand)DeleteTriggersCommand).NotifyCanExecuteChanged();
}
