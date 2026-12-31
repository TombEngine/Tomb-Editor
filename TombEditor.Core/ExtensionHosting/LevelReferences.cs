using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.IO;
using TombLib.LevelData;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Finds the rooms and the objects that the data of the extensions names, as long as the level has them.
/// </summary>
/// <param name="level">The level.</param>
public sealed class LevelReferences(Level level)
{
    private readonly Lazy<HashSet<ObjectInstance>> _objects = new(() => [.. level.ExistingRooms.SelectMany(static room => room.AnyObjects)]);

    /// <summary>Finds the rooms of a part.</summary>
    /// <param name="part">The part.</param>
    /// <returns>The rooms in the order of the part, with <see langword="null"/> for each one that is gone.</returns>
    public IReadOnlyList<Room?> FindRooms(ExtensionPart part)
        => [.. part.Rooms.Select(reference => reference.Find<Room>(level.Rooms.Contains))];

    /// <summary>Finds the objects of a part.</summary>
    /// <param name="part">The part.</param>
    /// <returns>The objects in the order of the part, with <see langword="null"/> for each one that is gone.</returns>
    public IReadOnlyList<ObjectInstance?> FindObjects(ExtensionPart part)
        => [.. part.Objects.Select(reference => reference.Find<ObjectInstance>(_objects.Value.Contains))];
}
