#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>Says where the objects of one finding are, so that many objects of a kind in a room are one finding instead of one each.</summary>
internal static class PlacedObjects
{
    private const int MaxSectors = 10;

    /// <summary>Tells how many objects there are and on which sectors, in a sentence.</summary>
    /// <param name="objects">The objects of one kind in one room, at least one.</param>
    /// <returns>The sentence, with the first sectors of a long list.</returns>
    public static string Describe(IReadOnlyList<PositionBasedObjectInstance> objects)
    {
        string count = objects.Count == 1 ? "It is placed" : $"It is placed {objects.Count} times in the room,";
        return $"{count} at {Sectors(objects.Select(static instance => instance.SectorPosition))}.";
    }

    /// <summary>Lists sectors, each of them once, and cuts a long list.</summary>
    /// <param name="sectors">The sectors.</param>
    /// <returns>The sectors in words.</returns>
    public static string Sectors(IEnumerable<VectorInt2> sectors)
    {
        VectorInt2[] distinct = [.. sectors.Distinct()];
        string text = string.Join(", ", distinct.Take(MaxSectors).Select(static sector => $"({sector.X}, {sector.Y})"));

        return distinct.Length > MaxSectors ? $"{text} and {distinct.Length - MaxSectors} more" : text;
    }
}
