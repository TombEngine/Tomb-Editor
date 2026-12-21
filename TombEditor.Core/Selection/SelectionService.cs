using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TombEditor.Sessions;
using TombLib.LevelData;

namespace TombEditor.Selection;

/// <summary>
/// The selection of one level session, kept as one immutable state that a change replaces, so a reader on another thread always sees rooms, an object, sectors and a last kind
/// that belong together, and a change of the rooms clears the sectors in the same step.
/// </summary>
public sealed class SelectionService : ISelectionService, IDisposable
{
    private static readonly IReadOnlyList<Room> s_noRooms = Array.Empty<Room>();

    private readonly IMessenger _messenger;
    private readonly Level _level;

    private State _state;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="SelectionService"/> class with the room that the level of the session opens with selected (<see cref="SelectStartRoom"/>) and
    /// nothing else. Creating the service records that room in the level settings (<c>LastSelectedRoom</c>).
    /// </summary>
    /// <param name="messenger">The messenger of the editor, on which the changes are announced.</param>
    /// <param name="session">The level session that the selection belongs to.</param>
    public SelectionService(IMessenger messenger, LevelSession session)
    {
        _messenger = messenger;
        _level = session.Level;
        _state = State.Initial with { Rooms = FindStartRoom(_level) is { } room ? Array.AsReadOnly(new[] { room }) : s_noRooms };

        KeepStartRoom(_state.Rooms);
    }

    /// <inheritdoc/>
    public IReadOnlyList<Room> Rooms => Volatile.Read(ref _state).Rooms;

    /// <inheritdoc/>
    public Room? Room => Volatile.Read(ref _state).Rooms.FirstOrDefault();

    /// <inheritdoc/>
    public Room? PreviousRoom => _level.Rooms[Volatile.Read(ref _state).PreviousRoomIndex];

    /// <inheritdoc/>
    public ObjectInstance? Object => Volatile.Read(ref _state).Object;

    /// <inheritdoc/>
    public SectorSelection Sectors => Volatile.Read(ref _state).Sectors;

    /// <inheritdoc/>
    public SectorSelection HighlightedSectors => Volatile.Read(ref _state).HighlightedSectors;

    /// <inheritdoc/>
    public LastSelectionType LastKind => Volatile.Read(ref _state).LastKind;

    /// <inheritdoc/>
    public void SelectRooms(IReadOnlyList<Room> rooms)
    {
        if (rooms.Count == 0)
            throw new ArgumentException("The selected room list must contain at least one room.", nameof(rooms));

        if (rooms.Any(static room => room is null))
            throw new ArgumentException("The selected room list may not contain null.", nameof(rooms));

        if (rooms.Distinct().Count() != rooms.Count)
            throw new ArgumentException("The selected room list may not contain a room twice.", nameof(rooms));

        if (_isDisposed)
            return;

        State previous = _state;

        if (previous.Rooms.SequenceEqual(rooms))
            return;

        // The room selected before is kept by its place in the level, not as the room: the room of a place that was emptied would linger after a few deletions in a row.
        int previousRoomIndex = previous.Rooms.Count > 0 ? Math.Max(Array.IndexOf(_level.Rooms, previous.Rooms[0]), 0) : 0;
        State current = previous with { Rooms = Array.AsReadOnly(rooms.ToArray()), Sectors = SectorSelection.None, PreviousRoomIndex = previousRoomIndex };

        Volatile.Write(ref _state, current);
        KeepStartRoom(current.Rooms);
        _messenger.Send(new RoomSelectionChangedMessage(previous.Rooms, current.Rooms));

        if (previous.Sectors != SectorSelection.None)
            _messenger.Send(new SectorSelectionChangedMessage(previous.Sectors, SectorSelection.None));
    }

    /// <inheritdoc/>
    public void SelectStartRoom()
    {
        if (FindStartRoom(_level) is { } room)
            SelectRooms([room]);
    }

    /// <inheritdoc/>
    public void SelectObject(ObjectInstance? instance)
    {
        if (instance is { Room: null })
            throw new ArgumentException("The object to be selected is not inside a room.", nameof(instance));

        if (_isDisposed)
            return;

        State previous = _state;
        LastSelectionType lastKind = instance is ISpatial ? LastSelectionType.SpatialObject : previous.LastKind;

        if (ReferenceEquals(instance, previous.Object) && lastKind == previous.LastKind)
            return;

        Volatile.Write(ref _state, previous with { Object = instance, LastKind = lastKind });

        if (!ReferenceEquals(instance, previous.Object))
            _messenger.Send(new ObjectSelectionChangedMessage(previous.Object, instance));
    }

    /// <inheritdoc/>
    public void Forget(ObjectInstance removed)
    {
        ObjectInstance? selected = _state.Object;

        if (ReferenceEquals(removed, selected))
        {
            SelectObject(null);
        }
        else if (selected is ObjectGroup group && removed is ItemInstance item && !_isDisposed)
        {
            // Only an item leaves a group here. A group that holds a removed object of another kind keeps it; the deletion that removes such an object clears the selection itself.
            group.Remove(item);

            if (!group.Any())
                SelectObject(null);
        }
    }

    /// <inheritdoc/>
    public void NoteObjectSelected()
    {
        if (_isDisposed)
            return;

        Volatile.Write(ref _state, _state with { LastKind = LastSelectionType.SpatialObject });
    }

    /// <inheritdoc/>
    public void SelectSectors(SectorSelection selection)
    {
        if (_isDisposed)
            return;

        State previous = _state;
        LastSelectionType lastKind = selection != SectorSelection.None ? LastSelectionType.Sector : previous.LastKind;

        if (selection == previous.Sectors && lastKind == previous.LastKind)
            return;

        Volatile.Write(ref _state, previous with { Sectors = selection, LastKind = lastKind });

        if (selection != previous.Sectors)
            _messenger.Send(new SectorSelectionChangedMessage(previous.Sectors, selection));
    }

    /// <inheritdoc/>
    public void ClearSectors()
        => SelectSectors(SectorSelection.None);

    /// <inheritdoc/>
    public void HighlightSectors(SectorSelection highlight)
    {
        if (_isDisposed)
            return;

        State previous = _state;

        if (highlight == previous.HighlightedSectors)
            return;

        Volatile.Write(ref _state, previous with { HighlightedSectors = highlight });
        _messenger.Send(new SectorHighlightChangedMessage(previous.HighlightedSectors, highlight));
    }

    /// <summary>
    /// Ends the service with its level session: from now on it ignores every change and sends nothing, so a late caller that still holds it cannot announce a selection of a level
    /// that is gone.
    /// </summary>
    public void Dispose()
        => _isDisposed = true;

    // The settings of the level keep the selected room, so that the level opens with it the next time.
    private void KeepStartRoom(IReadOnlyList<Room> rooms)
    {
        if (rooms.Count > 0)
            _level.Settings.LastSelectedRoom = Array.IndexOf(_level.Rooms, rooms[0]);
    }

    // The room that the level keeps as the last selected one when it is still there, else the first room.
    private static Room? FindStartRoom(Level level)
    {
        int last = level.Settings.LastSelectedRoom;

        if (last >= 0 && last < level.Rooms.Length && level.Rooms[last] is { } lastRoom)
            return lastRoom;

        return level.Rooms.FirstOrDefault(static room => room is not null);
    }

    private sealed record State(
        IReadOnlyList<Room> Rooms,
        int PreviousRoomIndex,
        ObjectInstance? Object,
        SectorSelection Sectors,
        SectorSelection HighlightedSectors,
        LastSelectionType LastKind)
    {
        public static State Initial { get; } = new(s_noRooms, 0, null, SectorSelection.None, SectorSelection.None, LastSelectionType.None);
    }
}
