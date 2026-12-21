#nullable enable

using TombEditor.Settings;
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
/// Undoes a change of the opacity or the effect of a portal. Both are plain values of the portal object,
/// so the instance does not cover portals that were replaced by a clone or removed from their room.
/// </summary>
public class PortalPropertyUndoInstance : EditorUndoRedoInstance
{
    private readonly PortalInstance _portal;
    private readonly PortalOpacity _opacity;
    private readonly PortalEffectType _effect;

    public PortalPropertyUndoInstance(EditorUndoManager parent, PortalInstance portal) : base(parent, portal.Room)
    {
        _portal = portal;
        _opacity = portal.Opacity;
        _effect = portal.Effect;

        Valid = () => Room is not null && Room.ExistsInLevel && _portal.Room == Room;

        UndoAction = () =>
        {
            bool opacityChanged = _portal.Opacity != _opacity;

            _portal.Opacity = _opacity;
            _portal.Effect = _effect;

            if (opacityChanged)
            {
                Room.Rebuild(Parent.Editor.ShouldRelight, Parent.Editor.Settings.Get(ViewportSettings.HighQualityLightPreview));
                Parent.Editor.RoomGeometryChange(Room);
            }

            Parent.Editor.ObjectChange(_portal, ObjectChangeType.Change);
        };

        RedoInstance = () => new PortalPropertyUndoInstance(Parent, _portal);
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
