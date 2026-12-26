using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;

namespace TombEditor.Documents;

/// <summary>
/// The change notices of a level: whoever changed the level calls the one for what it changed, and the level document announces it (<see cref="ILevelDocument.Announce{TChange}"/>).
/// </summary>
public static class LevelDocumentNotices
{
    /// <summary>Announces a change of an object that is in a room. A group is announced as one change for each of its objects.</summary>
    /// <param name="document">The document of the level.</param>
    /// <param name="instance">The object.</param>
    /// <param name="changeType">What happened to the object.</param>
    public static void AnnounceObjectChange(this ILevelDocument document, ObjectInstance instance, ObjectChangeType changeType)
    {
        ArgumentNullException.ThrowIfNull(instance);

        document.AnnounceObjectChange(instance, changeType, instance.Room);
    }

    /// <summary>Announces a change of an object. A group is announced as one change for each of its objects.</summary>
    /// <param name="document">The document of the level.</param>
    /// <param name="instance">The object.</param>
    /// <param name="changeType">What happened to the object.</param>
    /// <param name="room">The room of the object; for a removed object, the room that it was removed from.</param>
    public static void AnnounceObjectChange(this ILevelDocument document, ObjectInstance instance, ObjectChangeType changeType, Room room)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(room);

        if (instance is not ObjectGroup group)
        {
            document.Announce(new ObjectChangedMessage(room, instance, changeType));
            return;
        }

        // Whoever hears of a member may take it out of the group.
        foreach (PositionBasedObjectInstance member in group.ToList())
            document.Announce(new ObjectChangedMessage(room, member, changeType));
    }

    /// <summary>Announces a change of several objects, each in its room.</summary>
    /// <param name="document">The document of the level.</param>
    /// <param name="instances">The objects.</param>
    /// <param name="changeType">What happened to the objects.</param>
    public static void AnnounceObjectChange(this ILevelDocument document, IEnumerable<ObjectInstance> instances, ObjectChangeType changeType)
    {
        foreach (ObjectInstance instance in instances)
            document.AnnounceObjectChange(instance, changeType);
    }

    /// <summary>Announces a change of several objects of one room.</summary>
    /// <param name="document">The document of the level.</param>
    /// <param name="instances">The objects.</param>
    /// <param name="changeType">What happened to the objects.</param>
    /// <param name="room">The room of the objects; for removed objects, the room that they were removed from.</param>
    public static void AnnounceObjectChange(this ILevelDocument document, IEnumerable<ObjectInstance> instances, ObjectChangeType changeType, Room room)
    {
        foreach (ObjectInstance instance in instances)
            document.AnnounceObjectChange(instance, changeType, room);
    }

    /// <summary>Announces that rooms were added to the level or removed from it.</summary>
    /// <param name="document">The document of the level.</param>
    public static void AnnounceRoomListChange(this ILevelDocument document)
        => document.Announce(new RoomListChangedMessage());

    /// <summary>Announces a change of the properties of a room: its name, its flags or another setting of the room as a whole.</summary>
    /// <param name="document">The document of the level.</param>
    /// <param name="room">The room.</param>
    public static void AnnounceRoomPropertiesChange(this ILevelDocument document, Room room)
    {
        ArgumentNullException.ThrowIfNull(room);

        document.Announce(new RoomPropertiesChangedMessage(room));
    }

    /// <summary>Announces a change of the sectors of a room: their flags, a trigger or a portal on them.</summary>
    /// <param name="document">The document of the level.</param>
    /// <param name="room">The room.</param>
    public static void AnnounceRoomSectorPropertiesChange(this ILevelDocument document, Room room)
    {
        ArgumentNullException.ThrowIfNull(room);

        document.Announce(new RoomSectorPropertiesChangedMessage(room));
    }

    /// <summary>Announces a change of the geometry of a room.</summary>
    /// <param name="document">The document of the level.</param>
    /// <param name="room">The room.</param>
    public static void AnnounceRoomGeometryChange(this ILevelDocument document, Room room)
        => document.Announce(new RoomGeometryChangedMessage(room));

    /// <summary>Announces a change of the textures on the faces of a room.</summary>
    /// <param name="document">The document of the level.</param>
    /// <param name="room">The room.</param>
    public static void AnnounceRoomTextureChange(this ILevelDocument document, Room room)
        => document.Announce(new RoomTextureChangedMessage(room));

    /// <summary>Announces that a room was moved.</summary>
    /// <param name="document">The document of the level.</param>
    /// <param name="room">The room.</param>
    public static void AnnounceRoomPositionChange(this ILevelDocument document, Room room)
        => document.Announce(new RoomPositionChangedMessage(room));

    /// <summary>Announces that the list of wads of the level changed, or a wad of it was loaded again.</summary>
    /// <param name="document">The document of the level.</param>
    /// <param name="watchFiles">Whether the watcher of the level files watches the files of the new list.</param>
    public static void AnnounceLoadedWadsChange(this ILevelDocument document, bool watchFiles = true)
        => document.Announce(new LoadedWadsChangedMessage(watchFiles));

    /// <summary>Announces that the list of sound catalogs of the level changed, or a catalog of it was loaded again.</summary>
    /// <param name="document">The document of the level.</param>
    /// <param name="watchFiles">Whether the watcher of the level files watches the files of the new list.</param>
    public static void AnnounceLoadedSoundCatalogsChange(this ILevelDocument document, bool watchFiles = true)
        => document.Announce(new LoadedSoundCatalogsChangedMessage(watchFiles));

    /// <summary>Announces that the list of textures of the level changed, or a texture of it was loaded again.</summary>
    /// <param name="document">The document of the level.</param>
    /// <param name="textureToSelect">The texture that the texture panel shows now, or <see langword="null"/> to keep the one it shows.</param>
    /// <param name="watchFiles">Whether the watcher of the level files watches the files of the new list.</param>
    public static void AnnounceLoadedTexturesChange(this ILevelDocument document, LevelTexture? textureToSelect = null, bool watchFiles = true)
        => document.Announce(new LoadedTexturesChangedMessage(textureToSelect, watchFiles));

    /// <summary>Announces that the list of imported geometry of the level changed, or a model of it was loaded again.</summary>
    /// <param name="document">The document of the level.</param>
    /// <param name="watchFiles">Whether the watcher of the level files watches the files of the new list.</param>
    public static void AnnounceLoadedImportedGeometriesChange(this ILevelDocument document, bool watchFiles = true)
        => document.Announce(new LoadedImportedGeometriesChangedMessage(watchFiles));

    /// <summary>Announces that the script of the level was loaded again.</summary>
    /// <param name="document">The document of the level.</param>
    public static void AnnounceLoadedScriptsChange(this ILevelDocument document)
        => document.Announce(new LoadedScriptsChangedMessage());

    /// <summary>Announces a change of the animated textures of the level.</summary>
    /// <param name="document">The document of the level.</param>
    public static void AnnounceAnimatedTexturesChange(this ILevelDocument document)
        => document.Announce(new AnimatedTexturesChangedMessage());

    /// <summary>Announces a change of the sounds of the textures of the level.</summary>
    /// <param name="document">The document of the level.</param>
    public static void AnnounceTextureSoundsChange(this ILevelDocument document)
        => document.Announce(new TextureSoundsChangedMessage());

    /// <summary>Announces a change of the bump maps of the textures of the level.</summary>
    /// <param name="document">The document of the level.</param>
    public static void AnnounceBumpmapsChange(this ILevelDocument document)
        => document.Announce(new BumpmapsChangedMessage());

    /// <summary>Announces a change of the event sets of the level.</summary>
    /// <param name="document">The document of the level.</param>
    public static void AnnounceEventSetsChange(this ILevelDocument document)
        => document.Announce(new EventSetsChangedMessage());

    /// <summary>Announces a change of the merged statics of the level.</summary>
    /// <param name="document">The document of the level.</param>
    public static void AnnounceMergedStaticsChange(this ILevelDocument document)
        => document.Announce(new MergedStaticsChangedMessage());

    /// <summary>Announces that the level is for another game version.</summary>
    /// <param name="document">The document of the level.</param>
    public static void AnnounceGameVersionChange(this ILevelDocument document)
        => document.Announce(new GameVersionChangedMessage());
}
