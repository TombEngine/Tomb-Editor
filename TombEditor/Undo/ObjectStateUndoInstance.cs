#nullable enable

using System;
using TombEditor.Documents;
using TombLib.LevelData;

namespace TombEditor;

/// <summary>
/// Undoes a change of the values of one object that the other undo instances do not cover: the type, the target and the sectors of a trigger, the mode of a camera, the depth of field of a
/// flyby camera, the event set of a volume or the lighting of an imported geometry. The caller gives a capture (see <see cref="ObjectStateCaptures"/>): a function that reads the values of the
/// object now. The undo writes back what was captured when the step was made; its redo captures the values at the moment of the undo.
/// </summary>
public sealed class ObjectStateUndoInstance : EditorUndoRedoInstance
{
    private readonly Func<ObjectState> _capture;
    private readonly ObjectState _before;

    /// <summary>
    /// Captures the values of an object. Call it before the values change.
    /// </summary>
    /// <param name="parent">The undo manager.</param>
    /// <param name="instance">The object, which is part of a room.</param>
    /// <param name="capture">Reads the values of the object.</param>
    public ObjectStateUndoInstance(EditorUndoManager parent, ObjectInstance instance, Func<ObjectState> capture)
        : base(parent, instance.Room)
    {
        _capture = capture;
        _before = capture();

        Valid = () => instance.Room is { ExistsInLevel: true } && ReferenceEquals(instance.Room, Room);

        UndoAction = () =>
        {
            _before.Restore();

            Parent.Document.AnnounceObjectChange(instance, ObjectChangeType.Change);

            if (instance is SectorBasedObjectInstance && instance.Room is { } room)
                Parent.Document.AnnounceRoomSectorPropertiesChange(room);
        };

        RedoInstance = () => new ObjectStateUndoInstance(Parent, instance, capture);
    }

    internal override bool HasChanged()
        => !_before.IsSameAs(_capture());
}
