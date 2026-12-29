#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>Says where the objects of one finding are, so that many objects of a kind in a room are one finding instead of one each.</summary>
internal static class PlacedObjects
{
    private static readonly FindingFormat s_once = new("PlacedObjects.Once", "It is placed at {0}.");
    private static readonly FindingFormat s_several = new("PlacedObjects.Several", "It is placed {0} times in the room.");

    /// <summary>Tells how many objects there are, or on which sector the only one is, in a sentence.</summary>
    /// <param name="objects">The objects of one kind in one room, at least one.</param>
    /// <returns>The sentence.</returns>
    public static FindingText Describe(IReadOnlyList<PositionBasedObjectInstance> objects)
    {
        VectorInt2 first = objects[0].SectorPosition;

        return objects.Count == 1 ? s_once.With($"({first.X}, {first.Y})") : s_several.With(objects.Count);
    }

    /// <summary>Makes a place of each of several objects.</summary>
    /// <param name="objects">The objects of one kind in one room.</param>
    /// <returns>The places, or an empty list for one object, which the finding has itself.</returns>
    public static IReadOnlyList<LevelFindingPlace> Places(IReadOnlyList<PositionBasedObjectInstance> objects)
        => objects.Count == 1 ? [] : [.. objects.Select(static instance => new LevelFindingPlace(instance.SectorPosition, NameOf(instance)) { Object = instance })];

    // The room stands in the row above.
    private static string NameOf(PositionBasedObjectInstance instance)
        => instance is ItemInstance item ? item.ItemType.ToString() : instance.ToShortString();
}
