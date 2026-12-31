#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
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

            Parent.Document.AnnounceRoomPropertiesChange(Room);
            Parent.Document.AnnounceRoomPropertiesChange(_alternateOpposite);
        };

        RedoInstance = () => new AlternateGroupUndoInstance(Parent, Room, _alternateOpposite);
    }

    internal override IEnumerable<Room> FindRooms() => base.FindRooms().Append(_alternateOpposite);
}

/// <summary>
/// Undoes a change of the opacity, the effect or the reflections of the mirror of a portal. They are plain values of the portal object,
/// so the instance does not cover portals that were replaced by a clone or removed from their room.
/// </summary>
public class PortalPropertyUndoInstance : EditorUndoRedoInstance
{
    private readonly PortalInstance _portal;
    private readonly PortalOpacity _opacity;
    private readonly PortalEffectType _effect;
    private readonly PortalProperties _reflections;

    public PortalPropertyUndoInstance(EditorUndoManager parent, PortalInstance portal) : base(parent, portal.Room)
    {
        _portal = portal;
        _opacity = portal.Opacity;
        _effect = portal.Effect;
        _reflections = CopyReflections(portal.Properties, new PortalProperties());

        Valid = () => Room is not null && Room.ExistsInLevel && _portal.Room == Room;

        UndoAction = () =>
        {
            bool opacityChanged = _portal.Opacity != _opacity;

            _portal.Opacity = _opacity;
            _portal.Effect = _effect;
            CopyReflections(_reflections, _portal.Properties);

            if (opacityChanged)
            {
                Parent.RebuildRoom(Room);
                Parent.Document.AnnounceRoomGeometryChange(Room);
            }

            Parent.Document.AnnounceObjectChange(_portal, ObjectChangeType.Change);
        };

        RedoInstance = () => new PortalPropertyUndoInstance(Parent, _portal);
    }

    private static PortalProperties CopyReflections(PortalProperties from, PortalProperties to)
    {
        (to.ReflectLara, to.ReflectMoveables, to.ReflectStatics, to.ReflectSprites, to.ReflectLights) =
            (from.ReflectLara, from.ReflectMoveables, from.ReflectStatics, from.ReflectSprites, from.ReflectLights);

        return to;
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

            Parent.Document.AnnounceRoomPropertiesChange(Room);
            Parent.Document.AnnounceRoomListChange();
        };

        RedoInstance = () => new RoomNameUndoInstance(Parent, Room);
    }
}
