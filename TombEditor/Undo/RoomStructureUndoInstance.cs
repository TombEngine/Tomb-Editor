#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombLib.LevelData;

namespace TombEditor;

/// <summary>
/// Undo and redo for room structure operations (delete, split, merge, crop, rotate and mirror, flip room create and
/// delete, split sector object). It restores a <see cref="RoomStructureSnapshot"/> into the same room and object
/// instances, so older undo entries that refer to them stay valid.
/// </summary>
/// <remarks>
/// Create the instance BEFORE the operation changes anything and push it only when the operation really changed the
/// level. Never push it from inside an undo action.
/// </remarks>
public sealed class RoomStructureUndoInstance : EditorUndoRedoInstance
{
    private readonly RoomStructureSnapshot _snapshot;
    private readonly IReadOnlyList<Room> _selectedRooms;
    private readonly SectorSelection _selectedSectors;
    private readonly ObjectInstance? _selectedObject;

    public RoomStructureUndoInstance(EditorUndoManager parent, IEnumerable<Room> rooms)
        : base(parent, null!)
    {
        var editor = parent.Editor;

        _snapshot = RoomStructureSnapshot.Capture(editor.Level, rooms);
        _selectedRooms = editor.SelectedRooms ?? [];
        _selectedSectors = editor.SelectedSectors;
        _selectedObject = editor.SelectedObject;

        Valid = () => ReferenceEquals(Parent.Editor.Level, _snapshot.Level);
        UndoAction = Restore;

        // The redo instance is created before the undo action runs, so it records the state the operation left.
        RedoInstance = () => new RoomStructureUndoInstance(Parent, _snapshot.Rooms.Concat(_snapshot.GetRoomsCreatedSinceCapture()));
    }

    private void Restore()
    {
        var editor = Parent.Editor;
        var level = editor.Level;

        editor.RaiseEvent(new Editor.SuspendRenderingEvent());

        try
        {
            var scanned = _snapshot.Rooms.Concat(_snapshot.GetRoomsCreatedSinceCapture()).Distinct().ToList();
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

            RestoreSelection(editor, rooms);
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

    private void RestoreSelection(Editor editor, IReadOnlyCollection<Room> rooms)
    {
        var existing = editor.Level.ExistingRooms;
        var selection = _selectedRooms.Where(existing.Contains).ToList();

        if (selection.Count == 0)
        {
            var fallback = rooms.FirstOrDefault() ?? existing.FirstOrDefault();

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
