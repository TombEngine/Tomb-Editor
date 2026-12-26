using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Picks;
using TombEditor.Sessions;
using TombEditor.Viewport;
using TombLib.LevelData;

namespace TombEditor.Selection;

/// <summary>
/// Repairs the selection of one level session when a change of its level took away what the selection held: rooms that left the level leave the selected rooms, and a removed
/// object leaves the selection and the bookmark.
/// </summary>
/// <remarks>
/// It hears the changes on the channel of its session (<see cref="LevelSessionChannel"/>), so the selection is repaired before any view hears of the change. It is a service of
/// the session and ends with it.
/// </remarks>
public sealed class SelectionRepair : IDisposable
{
    private readonly LevelSession _session;
    private readonly ISelectionService _selection;
    private readonly IPickService _picks;
    private readonly ICameraRequests _camera;
    private readonly IMessenger _messenger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SelectionRepair"/> class, which follows the changes of the level of the session from now on.
    /// </summary>
    /// <param name="session">The level session, whose level holds the rooms that may stay selected.</param>
    /// <param name="selection">The selection of the session, which is repaired.</param>
    /// <param name="picks">The picks of the session, whose bookmark a removed object leaves.</param>
    /// <param name="camera">The requests to the camera of the 3D view, which frames the new selected room when the selected room left the level.</param>
    /// <param name="messenger">The messenger of the program, on which the changes of the level are heard.</param>
    public SelectionRepair(LevelSession session, ISelectionService selection, IPickService picks, ICameraRequests camera, IMessenger messenger)
    {
        _session = session;
        _selection = selection;
        _picks = picks;
        _camera = camera;
        _messenger = messenger;

        _messenger.RegisterInSession<SelectionRepair, RoomListChangedMessage>(this, session, static (repair, _) => repair.KeepRoomsOfLevel());
        _messenger.RegisterInSession<SelectionRepair, ObjectChangedMessage>(this, session, static (repair, message) => repair.ForgetRemoved(message));
    }

    /// <summary>Ends the repair with its session: it hears no change from now on.</summary>
    public void Dispose()
        => _messenger.UnregisterAll(this);

    // Keeps the selected rooms that are still in the level, in their order. With none left the room that the level opens with is selected; when the selected room left, the
    // camera frames the room that is selected now. A selected object whose room left is deselected.
    private void KeepRoomsOfLevel()
    {
        if (_selection.Rooms.Count == 0)
            return;

        List<Room> kept = [.. _selection.Rooms.Intersect(_session.Level.ExistingRooms)];
        Room? selectedRoom = _selection.Room;

        if (kept.Count == 0)
        {
            _selection.SelectStartRoom();
        }
        else
        {
            _selection.SelectRooms(kept);

            if (_selection.Room != selectedRoom)
                _camera.ResetCamera(true);
        }

        if (_selection.Object is { } selected && !kept.Contains(selected.Room))
            _selection.SelectObject(null);
    }

    // A removed object leaves the selection first and then the bookmark, so the views hear of the selection before the bookmark.
    private void ForgetRemoved(ObjectChangedMessage change)
    {
        if (change.ChangeType != ObjectChangeType.Remove)
            return;

        _selection.Forget(change.Object);
        _picks.Forget(change.Object);
    }
}
