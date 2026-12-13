#nullable enable

using TombLib.LevelData;

namespace TombEditor;

/// <summary>
/// Undoes a change of the flip group number, which is written to both rooms of a flip pair.
/// It does not cover creating or deleting the flipped room.
/// </summary>
public class AlternateGroupUndoInstance : EditorUndoRedoInstance
{
    private readonly Room _alternateOpposite;
    private readonly short _group;
    private readonly short _oppositeGroup;

    public AlternateGroupUndoInstance(EditorUndoManager parent, Room room, Room alternateOpposite) : base(parent, room)
    {
        _alternateOpposite = alternateOpposite;
        _group = room.AlternateGroup;
        _oppositeGroup = alternateOpposite.AlternateGroup;

        Valid = () => Room is not null && Room.ExistsInLevel && _alternateOpposite.ExistsInLevel && Room.AlternateOpposite == _alternateOpposite;

        UndoAction = () =>
        {
            Room.AlternateGroup = _group;
            _alternateOpposite.AlternateGroup = _oppositeGroup;

            Parent.Editor.RoomPropertiesChange(Room);
            Parent.Editor.RoomPropertiesChange(_alternateOpposite);
        };

        RedoInstance = () => new AlternateGroupUndoInstance(Parent, Room, _alternateOpposite);
    }
}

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
