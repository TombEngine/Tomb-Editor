#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TombEditor.Commands.Objects;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.WPF;

namespace TombEditor.Features.DockableViews.ObjectList;

public sealed class ObjectEntry : ObservableObject
{
    private string _text;

    public ObjectInstance Instance { get; }
    public string Text => _text;

    public ObjectEntry(ObjectInstance instance)
    {
        Instance = instance;
        _text = instance.ToShortString();
    }

    public void RefreshText() => SetProperty(ref _text, Instance.ToShortString(), nameof(Text));
}

/// <summary>
/// The rows of the object list panel: the objects of the selected room and its ghost blocks. The selected rows and the selection of the editor are the same thing (<see cref="ISelectionService.Objects"/>):
/// several rows select what picking their objects in the 3D view selects, so every command of the menus and the keys acts on all of them, and a group picked in the 3D view selects its rows.
/// </summary>
/// <remarks>
/// What the user selects in the list replaces the selection of the editor, also the members of a group that are in another room and so have no row. Rows whose objects cannot be in a group (ghost
/// blocks) are selected beside the others: the delete takes them too, a move or a copy leaves them out. With nothing but ghost blocks selected, the raise and lower keys reshape all of them,
/// and a copy or a cut takes a single one and refuses several.
/// </remarks>
internal partial class ObjectListViewModel : ObservableObject
{
    private readonly ViewMessages _messages;
    private readonly ILevelSessionHost _sessions;
    private readonly ICurrent<ISelectionService> _selection;
    private readonly ICurrent<ObjectDeletionCommands> _deletion;
    private readonly IPanelActions _actions;
    private bool _suppressEditorSync;
    private bool _disposed;

    public ObservableCollection<ObjectEntry> Objects { get; } = new();

    private IReadOnlyList<ObjectEntry> _selectedItems = [];

    /// <summary>Gets the selected rows, in the order in which their objects were selected. The view shows them, and tells what the user selects through <see cref="SelectRows"/>.</summary>
    public IReadOnlyList<ObjectEntry> SelectedItems
    {
        get => _selectedItems;
        private set
        {
            if (value.SequenceEqual(_selectedItems))
                return;

            SetProperty(ref _selectedItems, value);
            EditObjectCommand.NotifyCanExecuteChanged();
            DeleteObjectsCommand.NotifyCanExecuteChanged();
        }
    }

    /// <summary>Gets the command that opens the properties of the object of the selected row; several rows have none in common.</summary>
    public IRelayCommand EditObjectCommand { get; }

    /// <summary>Gets the command that deletes what is selected, as the Delete key does.</summary>
    public IRelayCommand DeleteObjectsCommand { get; }

    private ISelectionService Selection => _selection.Value;

    /// <summary>Initializes a new instance of the <see cref="ObjectListViewModel"/> class, which shows the objects of the selected room until <see cref="Cleanup"/>.</summary>
    /// <param name="messages">The messages of the services.</param>
    /// <param name="sessions">Holds the open level.</param>
    /// <param name="selection">The selection of the user.</param>
    /// <param name="deletion">Deletes objects after a question.</param>
    /// <param name="actions">Opens the window of an object.</param>
    public ObjectListViewModel(
        ViewMessages messages,
        ILevelSessionHost sessions,
        ICurrent<ISelectionService> selection,
        ICurrent<ObjectDeletionCommands> deletion,
        IPanelActions actions)
    {
        _messages = messages;
        _sessions = sessions;
        _selection = selection;
        _deletion = deletion;
        _actions = actions;

        messages.For(this)
            .On<RoomSelectionChangedMessage>(static (panel, change) => panel.OnRoomSelectionChanged(change))
            .On<GameVersionChangedMessage>(static (panel, _) => panel.ShowRoom())
            .On<ObjectChangedMessage>(static (panel, change) => panel.OnObjectChanged(change))
            .On<RoomSectorPropertiesChangedMessage>(static (panel, change) => panel.OnSectorsChanged(change.Room))
            .On<ObjectSelectionChangedMessage>(static (panel, _) => panel.SyncSelection());

        EditObjectCommand = new RelayCommand(EditSelected, () => SelectedItems.Count == 1);
        DeleteObjectsCommand = new RelayCommand(DeleteSelection, () => SelectedItems.Count > 0);

        ShowRoom();
    }

    public void Cleanup()
    {
        if (_disposed)
            return;
        _disposed = true;
        _messages.Stop(this);
    }

    /// <summary>
    /// Selects the objects of the rows that the user selected. The rows that the list loses because their objects left it are no choice of the user and change nothing in the editor.
    /// </summary>
    /// <param name="rows">The rows, in the order in which they were selected.</param>
    public void SelectRows(IReadOnlyList<ObjectEntry> rows)
    {
        // The bindings of a view may still run after its editor ended, which has no level then.
        if (_suppressEditorSync || _sessions.Current is null)
            return;

        SelectedItems = rows;
        Selection.SelectObjects([.. rows.Select(static row => row.Instance)]);
    }

    private void OnRoomSelectionChanged(RoomSelectionChangedMessage change)
    {
        if (change.IsOtherRoom)
            ShowRoom();
    }

    private void ShowRoom()
    {
        RebuildList();
        SyncSelection();
    }

    // A room that is resized, split or merged gets new ghost blocks and can lose objects, without a message for each of them.
    private void OnSectorsChanged(Room room)
    {
        if (room == Selection.Room && !Objects.Select(static row => row.Instance).ToHashSet().SetEquals([.. room.Objects, .. room.GhostBlocks]))
            ShowRoom();
    }

    private void OnObjectChanged(ObjectChangedMessage e)
    {
        // Portals and triggers are objects of the room too, but have no row here.
        if (e.Room != Selection.Room || e.Object is not (PositionBasedObjectInstance or GhostBlockInstance))
            return;

        // A group changes as one, for example when it is moved, and its members have rows of their own.
        if (e.Object is ObjectGroup group)
        {
            foreach (ObjectEntry row in Objects)
            {
                if (row.Instance is PositionBasedObjectInstance instance && group.Contains(instance))
                    row.RefreshText();
            }

            return;
        }

        _suppressEditorSync = true;
        try
        {
            switch (e.ChangeType)
            {
                case ObjectChangeType.Add:
                    // The list may have found the object already, after a change of the sectors.
                    if (Objects.All(row => row.Instance != e.Object))
                        Objects.Add(new ObjectEntry(e.Object));

                    break;

                case ObjectChangeType.Remove:
                    var toRemove = Objects.FirstOrDefault(o => o.Instance == e.Object);
                    if (toRemove is not null)
                        Objects.Remove(toRemove);
                    break;

                case ObjectChangeType.Change:
                    var toUpdate = Objects.FirstOrDefault(o => o.Instance == e.Object);
                    if (toUpdate is not null)
                    {
                        // Update the text in place so the list keeps its selection.
                        toUpdate.RefreshText();
                    }
                    else
                    {
                        RebuildList();
                    }
                    break;
            }
        }
        finally
        {
            _suppressEditorSync = false;
        }

        // A row that left is not selected any more, and an object can be selected before its row is there.
        SyncSelection();
    }

    private void RebuildList()
    {
        _suppressEditorSync = true;
        try
        {
            Objects.Clear();

            if (Selection.Room is not { } room)
                return;

            foreach (var o in room.Objects)
                Objects.Add(new ObjectEntry(o));

            foreach (var o in room.GhostBlocks)
                Objects.Add(new ObjectEntry(o));
        }
        finally
        {
            _suppressEditorSync = false;
        }
    }

    // Shows what is selected in the editor. An object of another room has no row.
    private void SyncSelection()
    {
        var selected = Selection.GetSingleObjects();

        if (selected.Count == 0)
        {
            SelectedItems = [];
            return;
        }

        var rows = new Dictionary<ObjectInstance, ObjectEntry>();

        foreach (ObjectEntry row in Objects)
            rows.TryAdd(row.Instance, row);

        SelectedItems = [.. selected.Select(rows.GetValueOrDefault).OfType<ObjectEntry>()];
    }

    private void EditSelected()
    {
        if (SelectedItems is [{ Instance: { } instance }])
            _actions.EditObject(instance, WPFUtils.GetWindowOwner());
    }

    private void DeleteSelection()
        => _deletion.Value.Delete(Selection.Objects, WPFUtils.GetWindowOwner());
}
