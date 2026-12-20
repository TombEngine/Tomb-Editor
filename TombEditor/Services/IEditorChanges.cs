#nullable enable

using System;
using System.Collections.Generic;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Services;

/// <summary>
/// The side of the editor that tells the views what changed: the editor events and the methods that raise them after a command changed the level.
/// </summary>
public interface IEditorChanges
{
    /// <summary>Occurs when the editor raises an event; the views listen to it.</summary>
    event Action<IEditorEvent> EditorEventRaised;

    /// <summary>Raises an event now, on the thread of the editor.</summary>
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

    /// <summary>Tells the views that objects were added, removed or changed.</summary>
    /// <param name="objects">The objects.</param>
    /// <param name="changeType">What happened to them.</param>
    /// <param name="room">The room of the objects, for objects that are no longer in a room.</param>
    void ObjectChange(IEnumerable<ObjectInstance> objects, ObjectChangeType changeType, Room room);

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

    /// <summary>Tells the views that a room was added, removed or moved in the list of rooms.</summary>
    void RoomListChange();

    /// <summary>Tells the views that a room moved.</summary>
    /// <param name="room">The room.</param>
    void RoomPositionChange(Room room);

    /// <summary>Marks the lighting of a room as outdated and computes it at once in the lighting mode.</summary>
    /// <param name="room">The room.</param>
    void UpdateRoomLighting(Room room);

    /// <summary>Marks the lighting of rooms as outdated and computes it at once in the lighting mode.</summary>
    /// <param name="rooms">The rooms.</param>
    void UpdateRoomsLighting(IEnumerable<Room> rooms);

    /// <summary>Computes the lighting of rooms now, whatever the mode, as the lighting mode does: the views show it at once. It changes no level data.</summary>
    /// <param name="rooms">The rooms.</param>
    void RelightRooms(IEnumerable<Room> rooms);

    /// <summary>Tells the views that the list of wads of the level changed.</summary>
    /// <param name="updateLevelSettingsFileWatcher">Whether the watcher of the level files follows the new list.</param>
    void LoadedWadsChange(bool updateLevelSettingsFileWatcher = true);

    /// <summary>Tells the views that the list of sound catalogs of the level changed.</summary>
    /// <param name="updateLevelSettingsFileWatcher">Whether the watcher of the level files follows the new list.</param>
    void LoadedSoundsCatalogsChange(bool updateLevelSettingsFileWatcher = true);

    /// <summary>Tells the views that the list of textures of the level changed.</summary>
    /// <param name="newToSelect">The texture to select, or <see langword="null"/> to keep the selection.</param>
    /// <param name="updateLevelSettingsFileWatcher">Whether the watcher of the level files follows the new list.</param>
    void LoadedTexturesChange(LevelTexture? newToSelect = null, bool updateLevelSettingsFileWatcher = true);

    /// <summary>Tells the views that the list of imported geometry of the level changed.</summary>
    /// <param name="updateLevelSettingsFileWatcher">Whether the watcher of the level files follows the new list.</param>
    void LoadedImportedGeometriesChange(bool updateLevelSettingsFileWatcher = true);

    /// <summary>Tells the views that the file name of the level changed.</summary>
    void LevelFileNameChange();

    /// <summary>Tells the views that the game version of the level changed.</summary>
    void GameVersionChange();

    /// <summary>Tells the views that the configuration changed.</summary>
    /// <param name="updateKeyboardShortcuts">Whether the views read the keyboard shortcuts again.</param>
    /// <param name="updateLayout">Whether the layout of the windows is applied again.</param>
    /// <param name="updateToolbarLayout">Whether the buttons of the toolbar are laid out again.</param>
    /// <param name="save">Whether the configuration is written to its file.</param>
    void ConfigurationChange(bool updateKeyboardShortcuts = false, bool updateLayout = false, bool updateToolbarLayout = false, bool save = false);

    /// <summary>Shows the user a message in a popup, which is no dialog.</summary>
    /// <param name="message">The text.</param>
    /// <param name="type">The kind of the message.</param>
    /// <param name="force">Whether the message is shown in the main window even when another window is active.</param>
    void SendMessage(string message = "", PopupType type = PopupType.None, bool force = false);
}
