#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Navigation;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;

namespace TombEditor.Features.DockableViews.RoomsPanel;

/// <summary>
/// Backs the rooms dockable panel: a flat list of every existing room in the level, with
/// two-way selection synchronized to <see cref="ISelectionService.Room"/>.
/// </summary>
internal partial class RoomsViewModel : ObservableObject
{
    private readonly ViewMessages _messages;
    private readonly ILevelSessionHost _sessions;
    private readonly ICurrent<ISelectionService> _selection;
    private readonly ICurrent<RoomNavigation> _navigation;
    private bool _suppressEditorSync;
    private bool _disposed;

    public ObservableCollection<Room> Rooms { get; } = new();

    private Room? _selectedRoom;
    public Room? SelectedRoom
    {
        get => _selectedRoom;
        set
        {
            if (!SetProperty(ref _selectedRoom, value))
                return;

            if (_suppressEditorSync || value is null)
                return;

            _navigation.Value.SelectRoom(value);
        }
    }

    /// <summary>Initializes a new instance of the <see cref="RoomsViewModel"/> class, which shows the rooms of the open level until <see cref="Cleanup"/>.</summary>
    /// <param name="messages">The messages of the services.</param>
    /// <param name="sessions">Holds the open level.</param>
    /// <param name="selection">The selection of the user.</param>
    /// <param name="navigation">Goes to rooms.</param>
    public RoomsViewModel(ViewMessages messages, ILevelSessionHost sessions, ICurrent<ISelectionService> selection, ICurrent<RoomNavigation> navigation)
    {
        _messages = messages;
        _sessions = sessions;
        _selection = selection;
        _navigation = navigation;

        messages.For(this)
            .On<LevelOpenedMessage>(static (panel, _) => panel.RebuildRooms())
            .On<RoomListChangedMessage>(static (panel, _) => panel.RebuildRooms())
            .On<RoomSelectionChangedMessage>(static (panel, change) => panel.OnRoomSelectionChanged(change))
            .On<RoomPropertiesChangedMessage>(static (panel, change) => panel.RefreshRoom(change.Room));

        RebuildRooms();
    }

    public void Cleanup()
    {
        if (_disposed)
            return;
        _disposed = true;
        _messages.Stop(this);
    }

    private void OnRoomSelectionChanged(RoomSelectionChangedMessage change)
    {
        if (!change.IsOtherRoom)
            return;

        _suppressEditorSync = true;
        try
        {
            SelectedRoom = _selection.Value.Room;
        }
        finally
        {
            _suppressEditorSync = false;
        }
    }

    // Refreshes the entry of a room, so the label of a renamed room updates in place.
    private void RefreshRoom(Room room)
    {
        int index = Rooms.IndexOf(room);
        if (index < 0)
            return;

        _suppressEditorSync = true;
        try
        {
            Rooms.RemoveAt(index);
            Rooms.Insert(index, room);
            SelectedRoom = _selection.Value.Room;
        }
        finally
        {
            _suppressEditorSync = false;
        }
    }

    private void RebuildRooms()
    {
        if (_sessions.Current is not { Level: { } level })
        {
            Rooms.Clear();
            return;
        }

        _suppressEditorSync = true;
        try
        {
            Rooms.Clear();
            foreach (Room room in level.ExistingRooms)
                Rooms.Add(room);

            SelectedRoom = _selection.Value.Room;
        }
        finally
        {
            _suppressEditorSync = false;
        }
    }
}
