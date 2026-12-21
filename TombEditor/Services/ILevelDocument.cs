#nullable enable

using System.Collections.Generic;
using TombLib.LevelData;

namespace TombEditor.Services;

/// <summary>
/// The level document as the undo history of a level session restores through it: the notices that tell the views what changed in the rooms, the objects and the settings of the
/// level, the lighting of rooms, and the apply of level settings. <see cref="Editor"/> implements it, because the document and its notices are still the editor's.
/// </summary>
public interface ILevelDocument
{
    /// <summary>Raises an event of the editor now, on the thread of the editor (the undo raises the pause and the resume of the rendering around a rebuild of rooms).</summary>
    /// <param name="eventObj">The event.</param>
    void RaiseEvent(IEditorEvent eventObj);

    /// <summary>Tells the views that an object was added, removed or changed.</summary>
    /// <param name="object">The object.</param>
    /// <param name="changeType">What happened to it.</param>
    void ObjectChange(ObjectInstance @object, ObjectChangeType changeType);

    /// <summary>Tells the views that an object was added, removed or changed.</summary>
    /// <param name="object">The object.</param>
    /// <param name="changeType">What happened to it.</param>
    /// <param name="room">The room of the object, for an object that is no longer in a room.</param>
    void ObjectChange(ObjectInstance @object, ObjectChangeType changeType, Room room);

    /// <summary>Tells the views that objects were added, removed or changed.</summary>
    /// <param name="objects">The objects.</param>
    /// <param name="changeType">What happened to them.</param>
    void ObjectChange(IEnumerable<ObjectInstance> objects, ObjectChangeType changeType);

    /// <summary>Tells the views that the properties of a room changed.</summary>
    /// <param name="room">The room.</param>
    void RoomPropertiesChange(Room room);

    /// <summary>Tells the views that the flags or the properties of the sectors of a room changed.</summary>
    /// <param name="room">The room.</param>
    void RoomSectorPropertiesChange(Room room);

    /// <summary>Tells the views that the geometry of a room changed.</summary>
    /// <param name="room">The room.</param>
    void RoomGeometryChange(Room room);

    /// <summary>Tells the views that the textures of a room changed.</summary>
    /// <param name="room">The room.</param>
    void RoomTextureChange(Room room);

    /// <summary>Tells the views that a room was added, removed or renamed in the list of rooms.</summary>
    void RoomListChange();

    /// <summary>Tells the views that the event sets of the level changed.</summary>
    void EventSetsChange();

    /// <summary>Tells the views that the animated texture sets of the level changed.</summary>
    void AnimatedTexturesChange();

    /// <summary>Marks the lighting of a room as outdated and computes it at once in the lighting mode.</summary>
    /// <param name="room">The room.</param>
    void UpdateRoomLighting(Room room);

    /// <summary>Marks the lighting of rooms as outdated and computes it at once in the lighting mode.</summary>
    /// <param name="rooms">The rooms.</param>
    void UpdateRoomsLighting(IEnumerable<Room> rooms);

    /// <summary>Applies new settings to the level and raises the events of what they changed.</summary>
    /// <param name="newSettings">The settings.</param>
    void UpdateLevelSettings(LevelSettings newSettings);
}
