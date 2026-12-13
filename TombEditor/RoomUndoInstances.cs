#nullable enable

using TombLib.LevelData;

namespace TombEditor;

/// <summary>
/// Undoes a rename of a room. <see cref="Room.Name"/> is not part of <see cref="RoomProperties"/>, so
/// <see cref="RoomPropertyUndoInstance"/> does not cover it.
/// </summary>
public class RoomNameUndoInstance : EditorUndoRedoInstance
{
    private readonly string _name;

    public RoomNameUndoInstance(EditorUndoManager parent, Room room) : base(parent, room)
    {
        _name = room.Name;

        Valid = () => Room is not null && Room.ExistsInLevel;

        UndoAction = () =>
        {
            Room.Name = _name;

            Parent.Editor.RoomPropertiesChange(Room);
            Parent.Editor.RoomListChange();
        };

        RedoInstance = () => new RoomNameUndoInstance(Parent, Room);
    }
}
