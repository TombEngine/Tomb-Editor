#nullable enable

using System;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombEditor.Rooms;
using TombLib.LevelData;

namespace TombEditor.Objects;

/// <summary>Takes an object out of its room, with the triggers that point at it, and tells the views. It makes no undo step.</summary>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="relight">Updates the lighting of a room.</param>
/// <param name="rebuild">Builds the geometry of a room again.</param>
public sealed class ObjectRemoval(ILevelDocument document, Action<Room> relight, Action<Room> rebuild)
{
    /// <summary>Initializes a new instance of the <see cref="ObjectRemoval"/> class.</summary>
    /// <param name="document">The document of the level, which announces what changed.</param>
    /// <param name="lighting">Lights the room of a removed light again.</param>
    /// <param name="roomRebuild">Builds the geometry of the rooms again.</param>
    public ObjectRemoval(ILevelDocument document, ILevelLighting lighting, RoomRebuild roomRebuild)
        : this(document, lighting.UpdateRoom, roomRebuild.Rebuild)
    { }

    /// <summary>Removes an object.</summary>
    /// <param name="instance">The object, which is in a room.</param>
    public void Remove(ObjectInstance instance)
    {
        Room room = instance.Room;
        Room? adjoiningRoom = (instance as PortalInstance)?.AdjoiningRoom;

        room.RemoveObject(room.Level, instance);

        foreach (Room affected in room.Level.DeleteTriggersForObject(instance))
            document.AnnounceRoomSectorPropertiesChange(affected);

        // The selection lets go of the object here.
        document.AnnounceObjectChange(instance, ObjectChangeType.Remove, room);

        if (instance is SectorBasedObjectInstance)
            document.AnnounceRoomSectorPropertiesChange(room);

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
        document.AnnounceRoomSectorPropertiesChange(room);
    }
}
