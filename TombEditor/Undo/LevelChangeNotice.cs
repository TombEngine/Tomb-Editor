#nullable enable

using TombEditor.Documents;
using TombLib.LevelData;

namespace TombEditor.Undo;

/// <summary>What the message of a change of the level tells the log of the unsaved changes (<see cref="LevelChangeLog"/>).</summary>
/// <param name="Title">What changed, in English words, for a change that no undo step names.</param>
/// <param name="Kinds">The kind of the change first, then the other kinds of an undo step that lead to the same message.</param>
/// <param name="Room">The room of the change, or <see langword="null"/>.</param>
/// <param name="Thing">What is counted: the object or the room, or <see langword="null"/> for a change of the level as a whole.</param>
internal sealed record LevelChangeNotice(string Title, UndoChangeKind[] Kinds, Room? Room = null, object? Thing = null)
{
    private static readonly UndoChangeKind[] s_geometry =
        [UndoChangeKind.Geometry, UndoChangeKind.RoomsAdded, UndoChangeKind.RoomsMoved, UndoChangeKind.RoomsRestructured, UndoChangeKind.LevelSettings];

    private static readonly UndoChangeKind[] s_sectors =
    [
        UndoChangeKind.Geometry, UndoChangeKind.ObjectsAdded, UndoChangeKind.ObjectsDeleted, UndoChangeKind.ObjectsMoved, UndoChangeKind.ObjectsChanged, UndoChangeKind.RoomsAdded,
        UndoChangeKind.RoomsMoved, UndoChangeKind.RoomsRestructured
    ];

    private static readonly UndoChangeKind[] s_textures = [UndoChangeKind.Geometry, UndoChangeKind.LevelSettings];
    private static readonly UndoChangeKind[] s_roomProperties = [UndoChangeKind.RoomProperties, UndoChangeKind.RoomsAdded, UndoChangeKind.RoomsMoved, UndoChangeKind.RoomsRestructured];
    private static readonly UndoChangeKind[] s_roomPosition = [UndoChangeKind.RoomsMoved, UndoChangeKind.RoomsRestructured];
    private static readonly UndoChangeKind[] s_roomList = [UndoChangeKind.RoomsRestructured, UndoChangeKind.RoomsAdded, UndoChangeKind.RoomsMoved, UndoChangeKind.RoomProperties];
    private static readonly UndoChangeKind[] s_objectAdded = [UndoChangeKind.ObjectsAdded, UndoChangeKind.RoomsAdded, UndoChangeKind.RoomsRestructured];
    private static readonly UndoChangeKind[] s_objectRemoved = [UndoChangeKind.ObjectsDeleted, UndoChangeKind.RoomsRestructured];

    private static readonly UndoChangeKind[] s_objectChanged =
        [UndoChangeKind.ObjectsChanged, UndoChangeKind.ObjectsMoved, UndoChangeKind.ObjectsAdded, UndoChangeKind.LuaNames, UndoChangeKind.EventSets];

    private static readonly UndoChangeKind[] s_eventSets = [UndoChangeKind.EventSets, UndoChangeKind.ObjectsChanged];
    private static readonly UndoChangeKind[] s_settings = [UndoChangeKind.LevelSettings];
    private static readonly UndoChangeKind[] s_other = [UndoChangeKind.Other];

    /// <summary>Reads a message.</summary>
    /// <param name="change">The message, or <see langword="null"/> when no message tells the change.</param>
    /// <param name="what">What changed, when the caller names it.</param>
    /// <returns>What the message tells.</returns>
    public static LevelChangeNotice Of(ILevelChange? change, string? what)
    {
        return change switch
        {
            RoomGeometryChangedMessage geometry => new("The geometry of rooms changed", s_geometry, geometry.Room, geometry.Room),
            RoomTextureChangedMessage texture => new("The textures of faces changed", s_textures, texture.Room, texture.Room),
            RoomSectorPropertiesChangedMessage sectors => new("The properties of sectors changed", s_sectors, sectors.Room, sectors.Room),
            RoomPropertiesChangedMessage properties => new("The properties of rooms changed", s_roomProperties, properties.Room, properties.Room),
            RoomPositionChangedMessage position => new("Rooms were moved", s_roomPosition, position.Room, position.Room),
            RoomListChangedMessage => new("The list of rooms changed", s_roomList),
            ObjectChangedMessage { ChangeType: ObjectChangeType.Add } added => new("Objects were added", s_objectAdded, added.Room, added.Object),
            ObjectChangedMessage { ChangeType: ObjectChangeType.Remove } removed => new("Objects were removed", s_objectRemoved, removed.Room, removed.Object),
            ObjectChangedMessage changed => new("Objects changed", s_objectChanged, changed.Room, changed.Object),
            EventSetsChangedMessage => new("The event sets changed", s_eventSets),
            LoadedTexturesChangedMessage => new("The textures of the level changed, or a file of theirs was loaded again", s_settings),
            LoadedWadsChangedMessage => new("The wads of the level changed, or a file of theirs was loaded again", s_settings),
            LoadedSoundCatalogsChangedMessage => new("The sound catalogs of the level changed, or a file of theirs was loaded again", s_settings),
            LoadedImportedGeometriesChangedMessage => new("The imported geometry of the level changed, or a file of theirs was loaded again", s_settings),
            LoadedScriptsChangedMessage => new("The script of the level changed", s_other),
            AnimatedTexturesChangedMessage => new("The animated textures changed", s_settings),
            BumpmapsChangedMessage => new("The bump maps changed", s_settings),
            TextureSoundsChangedMessage => new("The texture sounds changed", s_settings),
            MergedStaticsChangedMessage => new("The merged statics changed", s_settings),
            GameVersionChangedMessage => new("The game version changed", s_settings),
            _ => new(what ?? "A change that Tomb Editor does not name", s_other)
        };
    }
}
