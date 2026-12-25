#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TombEditor.Commands.Objects;
using TombEditor.Features.Dialogs;
using TombEditor.Selection;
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
public partial class ObjectListViewModel : ObservableObject
{
    private readonly Editor _editor;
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

    private ISelectionService Selection => _editor.Service<ISelectionService>();

    public ObjectListViewModel(Editor editor)
    {
        _editor = editor;
        _editor.EditorEventRaised += OnEditorEventRaised;

        EditObjectCommand = new RelayCommand(EditSelected, () => SelectedItems.Count == 1);
        DeleteObjectsCommand = new RelayCommand(DeleteSelection, () => SelectedItems.Count > 0);

        RebuildList();
        SyncSelection();
    }

    public void Cleanup()
    {
        if (_disposed)
            return;
        _disposed = true;
        _editor.EditorEventRaised -= OnEditorEventRaised;
    }

    /// <summary>
    /// Selects the objects of the rows that the user selected. The rows that the list loses because their objects left it are no choice of the user and change nothing in the editor.
    /// </summary>
    /// <param name="rows">The rows, in the order in which they were selected.</param>
    public void SelectRows(IReadOnlyList<ObjectEntry> rows)
    {
        // The bindings of a view may still run after its editor ended, which has no level then.
        if (_suppressEditorSync || _editor.Level is null)
            return;

        SelectedItems = rows;
        Selection.SelectObjects([.. rows.Select(static row => row.Instance)]);
    }

    private void OnEditorEventRaised(IEditorEvent obj)
    {
        if (obj is Editor.SelectedRoomChangedEvent || obj is Editor.GameVersionChangedEvent)
        {
            RebuildList();
            SyncSelection();
            return;
        }

        if (obj is Editor.ObjectChangedEvent e)
        {
            // Portals and triggers are objects of the room too, but have no row here.
            if (e.Room != _editor.SelectedRoom || e.Object is not (PositionBasedObjectInstance or GhostBlockInstance))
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
            return;
        }

        if (obj is Editor.SelectedObjectChangedEvent)
            SyncSelection();
    }

    private void RebuildList()
    {
        _suppressEditorSync = true;
        try
        {
            Objects.Clear();

            if (_editor.SelectedRoom is null)
                return;

            foreach (var o in _editor.SelectedRoom.Objects)
                Objects.Add(new ObjectEntry(o));

            foreach (var o in _editor.SelectedRoom.GhostBlocks)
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
            ObjectWindows.Edit(_editor, instance, WPFUtils.GetWindowOwner());
    }

    private void DeleteSelection()
        => ObjectDeletionCommands.Delete(_editor, Selection.Objects, WPFUtils.GetWindowOwner());
}
