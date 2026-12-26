#nullable enable

using System;
using TombEditor.Rooms;
using TombEditor.Services;
using TombLib.LevelData;

namespace TombEditor.Objects;

/// <summary>Takes an object out of its room, with the triggers that point at it, and tells the views. It makes no undo step.</summary>
/// <param name="changes">Announces what changed.</param>
/// <param name="relight">Updates the lighting of a room.</param>
/// <param name="rebuild">Builds the geometry of a room again.</param>
public sealed class ObjectRemoval(IEditorChanges changes, Action<Room> relight, Action<Room> rebuild)
{
    /// <summary>Initializes a new instance of the <see cref="ObjectRemoval"/> class for the level of an editor.</summary>
    /// <param name="editor">The editor.</param>
    public ObjectRemoval(Editor editor)
        : this(editor, editor.UpdateRoomLighting, new RoomRebuild(editor).Rebuild)
    { }

    /// <summary>Removes an object.</summary>
    /// <param name="instance">The object, which is in a room.</param>
    public void Remove(ObjectInstance instance)
    {
        Room room = instance.Room;
        Room? adjoiningRoom = (instance as PortalInstance)?.AdjoiningRoom;

        room.RemoveObject(room.Level, instance);

        foreach (Room affected in room.Level.DeleteTriggersForObject(instance))
            changes.RoomSectorPropertiesChange(affected);

        // The selection lets go of the object here.
        changes.ObjectChange(instance, ObjectChangeType.Remove, room);

        if (instance is SectorBasedObjectInstance)
            changes.RoomSectorPropertiesChange(room);

        if (instance is LightInstance)
            relight(room);

        if (instance is not PortalInstance)
            return;

        rebuild(room);

        if (adjoiningRoom is not null)
        {
            RebuildAndTell(adjoiningRoom);
            RebuildAndTell(adjoiningRoom.AlternateOpposite);
        }

        RebuildAndTell(room.AlternateOpposite);
    }

    private void RebuildAndTell(Room? room)
    {
        if (room is null)
            return;

        rebuild(room);
        changes.RoomSectorPropertiesChange(room);
    }
}
