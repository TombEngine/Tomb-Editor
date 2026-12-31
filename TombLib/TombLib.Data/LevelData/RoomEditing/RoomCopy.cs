#nullable enable

using System;
using System.Collections.Generic;

namespace TombLib.LevelData.RoomEditing;

/// <summary>Makes copies of rooms.</summary>
public static class RoomCopy
{
    /// <summary>Copies a room with its sectors and its objects, but without its portals.</summary>
    /// <param name="room">The room.</param>
    /// <param name="level">The level of the copy.</param>
    /// <returns>The copy, which has no place in the level yet.</returns>
    public static Room Create(Room room, Level level)
        => Create(room, level, static instance => instance is not PortalInstance);

    /// <summary>Copies a room with its sectors and some of its objects. The copy is no flip room and has none.</summary>
    /// <param name="room">The room.</param>
    /// <param name="level">The level of the copy.</param>
    /// <param name="decideToCopy">Tells which objects are copied, or <see langword="null"/> for none.</param>
    /// <param name="fullCopy">Whether to leave out clearing the links to a flip room. It makes no difference, because a new room has none.</param>
    /// <returns>The copy, which has no place in the level yet.</returns>
    public static Room Create(Room room, Level level, Predicate<ObjectInstance>? decideToCopy, bool fullCopy = false)
    {
        // Copy most variables
        var result = new Room(level, room.NumXSectors, room.NumZSectors, room.Properties.AmbientLight);
        result.Position = room.Position;
        if (!fullCopy)
        {
            result.AlternateBaseRoom = null;
            result.AlternateRoom = null;
            result.AlternateGroup = -1;
        }

        // Copy properties
        result.Properties = room.Properties.Clone();
        result.IgnoredFindings = room.IgnoredFindings;

        // Copy sectors
        result.Sectors = new Sector[room.NumXSectors, room.NumZSectors];
        for (int z = 0; z < room.NumZSectors; ++z)
            for (int x = 0; x < room.NumXSectors; ++x)
                result.Sectors[x, z] = room.Sectors[x, z].Clone();

        if (decideToCopy != null)
            CopyObjects(room, result, level, decideToCopy);

        return result;
    }

    /// <summary>Copies objects of a room into a copy of it that has none of them yet. Each copy gets a script ID of its own in an engine that has them.</summary>
    /// <param name="room">The room.</param>
    /// <param name="copy">The copy, which has the same sectors.</param>
    /// <param name="level">The level of the copy.</param>
    /// <param name="decideToCopy">Tells which objects are copied.</param>
    /// <returns>Each object that was copied, with its copy.</returns>
    public static IReadOnlyList<(ObjectInstance Source, ObjectInstance Copy)> CopyObjects(Room room, Room copy, Level level, Predicate<ObjectInstance> decideToCopy)
    {
        List<(ObjectInstance Source, ObjectInstance Copy)> copies = [];

        foreach (ObjectInstance instance in room.AnyObjects)
        {
            if (!decideToCopy(instance))
                continue;

            ObjectInstance copied = instance.Clone();

            copy.AddObjectAndSingularPortal(level, copied);
            copies.Add((instance, copied));

            if (copied is IHasScriptID scripted && level.Settings.Engine.Objects.HasScriptIds)
                scripted.AllocateNewScriptId();
        }

        return copies;
    }
}
