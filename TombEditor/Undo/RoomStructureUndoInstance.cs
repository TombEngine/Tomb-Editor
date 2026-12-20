#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor;

/// <summary>
/// Undo and redo for room structure operations (delete, split, merge, crop, rotate and mirror, flip room create and
/// delete, split sector object). It restores a <see cref="RoomStructureSnapshot"/> into the same room and object
/// instances, so older undo entries that refer to them stay valid.
/// </summary>
/// <remarks>
/// Create the instance BEFORE the operation changes anything, in a using declaration, and call <see cref="Push"/> when the
/// operation really changed the level (or <see cref="Discard"/> when it ended without a change). If the scope ends
/// without either, which means that the operation threw, the dispose rolls the level back to the snapshot.
/// Never push it from inside an undo action.
/// The undo is refused (the usual "level state changed" message) when the level no longer allows the restore, see
/// <see cref="RoomStructureSnapshot.CanRestore"/>.
/// </remarks>
public sealed class RoomStructureUndoInstance : EditorUndoRedoInstance, IDisposable
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly RoomStructureSnapshot _snapshot;
    private readonly IReadOnlyList<Room> _selectedRooms;
    private readonly SectorSelection _selectedSectors;
    private readonly ObjectInstance? _selectedObject;
    private RoomStructureUndoInstance? _redo;
    private bool _finished;

    /// <summary>
    /// Records the given rooms, their flip rooms, their portal neighbors and the rooms with triggers that point into them,
    /// together with the current selection.
    /// </summary>
    public RoomStructureUndoInstance(EditorUndoManager parent, IEnumerable<Room> rooms)
        : this(parent, rooms, null, null)
    { }

    private RoomStructureUndoInstance(
        EditorUndoManager parent,
        IEnumerable<Room> rooms,
        IEnumerable<Room>? lightRooms,
        IEnumerable<ObjectInstance>? extraObjects)
        : base(parent, null)
    {
        var editor = parent.Editor;

        _snapshot = RoomStructureSnapshot.Capture(editor.Level, rooms, lightRooms, extraObjects);
        _selectedRooms = editor.SelectedRooms ?? [];
        _selectedSectors = editor.SelectedSectors;
        _selectedObject = editor.SelectedObject;

        Valid = () => ReferenceEquals(Parent.Editor.Level, _snapshot.Level) && _snapshot.CanRestore();
        UndoAction = () =>
        {
            try
            {
                Restore();
            }
            finally
            {
                // The redo instance recorded the state before this restore; now it can tell which rooms the restore created.
                _redo?.Commit();
                _redo = null;
            }
        };

        // The redo instance is created before the undo action runs, so it records the state the operation left.
        // The rooms that were primary stay primary (with the rooms the operation created); the others stay light. The objects the operation
        // removed are recorded too, so that the redo gives them back their "removed" state (their room link) when it restores this state.
        RedoInstance = () => _redo = new RoomStructureUndoInstance(
            Parent,
            _snapshot.PrimaryRooms.Concat(_snapshot.CreatedRooms),
            _snapshot.Rooms.Skip(_snapshot.PrimaryRooms.Count),
            _snapshot.CapturedObjects);
    }

    /// <summary>
    /// The recorded state, for the tests.
    /// </summary>
    internal RoomStructureSnapshot Snapshot => _snapshot;

    /// <summary>
    /// Ends the operation: records the rooms it created and pushes the instance onto the undo stack.
    /// </summary>
    public void Push()
    {
        Commit();
        Parent.Push(this);
    }

    /// <summary>
    /// Gets the rooms that the operation changed: the rooms it was given with their flip rooms, and the rooms it created (known once it pushed).
    /// </summary>
    internal IEnumerable<Room> ChangedRooms => _snapshot.PrimaryRooms.Concat(_snapshot.CreatedRooms);

    /// <summary>
    /// Ends the operation without an undo entry, because it did not change the level.
    /// </summary>
    public void Discard()
        => _finished = true;

    /// <summary>
    /// Rolls the level back to the recorded state if the operation neither pushed nor discarded the instance.
    /// </summary>
    public void Dispose()
    {
        if (_finished)
            return;

        _finished = true;

        try
        {
            // Record the rooms the failed operation already created, so that the rollback frees their slots.
            _snapshot.Commit();
            Restore();
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "Rolling back a failed room operation did not complete.");
            Parent.Editor.SendMessage("A room operation failed and could not be rolled back completely. Save under a new name and check the rooms.", PopupType.Error);
        }
    }

    /// <summary>
    /// Ends the operation like <see cref="Push"/> does, for a caller that pushes this instance as part of a longer step.
    /// </summary>
    internal void Commit()
    {
        _finished = true;
        _snapshot.Commit();
    }

    private void Restore()
    {
        var editor = Parent.Editor;
        var level = editor.Level;

        editor.RaiseEvent(new Editor.SuspendRenderingEvent());

        try
        {
            var scanned = _snapshot.Rooms.Concat(_snapshot.CreatedRooms).Distinct().ToList();
            var objectsBefore = GetObjectRooms(level, scanned);

            var rooms = _snapshot.Restore();

            var objectsAfter = GetObjectRooms(level, scanned);

            Parallel.ForEach(rooms, room => room.Rebuild(relight: false));

            RaiseObjectEvents(editor, objectsBefore, objectsAfter);
            editor.RoomListChange();

            foreach (var room in rooms)
            {
                editor.RoomGeometryChange(room);
                editor.RoomPropertiesChange(room);
                editor.RoomSectorPropertiesChange(room);
            }

            RestoreSelection(editor);
            Parent.UpdateRoomsLighting(rooms);
        }
        finally
        {
            editor.RaiseEvent(new Editor.ResumeRenderingEvent());
        }
    }

    // Maps every object of the existing rooms among the given ones to the room that holds it.
    private static Dictionary<ObjectInstance, Room> GetObjectRooms(Level level, IEnumerable<Room> rooms)
    {
        var result = new Dictionary<ObjectInstance, Room>(ReferenceEqualityComparer.Instance);

        foreach (var room in rooms)
        {
            if (!level.Rooms.Contains(room))
                continue;

            foreach (var instance in room.AnyObjects)
                result[instance] = room;
        }

        return result;
    }

    // Lets the object list and other views see what disappeared, appeared or moved to another room.
    private static void RaiseObjectEvents(
        Editor editor,
        Dictionary<ObjectInstance, Room> before,
        Dictionary<ObjectInstance, Room> after)
    {
        foreach (var (instance, room) in before)
        {
            if (!after.TryGetValue(instance, out var restoredRoom) || restoredRoom != room)
                editor.ObjectChange(instance, ObjectChangeType.Remove, room);
        }

        foreach (var (instance, room) in after)
        {
            if (!before.TryGetValue(instance, out var previousRoom) || previousRoom != room)
                editor.ObjectChange(instance, ObjectChangeType.Add, room);
        }
    }

    private void RestoreSelection(Editor editor)
    {
        var existing = editor.Level.ExistingRooms;
        var selection = _selectedRooms.Where(existing.Contains).ToList();

        if (selection.Count == 0)
        {
            var fallback = _snapshot.PrimaryRooms.FirstOrDefault(existing.Contains) ?? existing.FirstOrDefault();

            if (fallback is not null)
                selection.Add(fallback);
        }

        if (selection.Count > 0)
            editor.SelectedRooms = selection;

        if (_selectedObject is not null and not ObjectGroup && _selectedObject.Room is { } objectRoom && existing.Contains(objectRoom))
            editor.SelectedObject = _selectedObject;
        else if (editor.SelectedObject is { } current && (current.Room is null || !existing.Contains(current.Room)))
            editor.SelectedObject = null;

        if (_selectedSectors.Valid && selection.Count > 0 && _selectedRooms.Count > 0 && selection[0] == _selectedRooms[0])
            editor.SelectedSectors = _selectedSectors;
    }
}
