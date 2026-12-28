#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>Says where the objects of one finding are, so that many objects of a kind in a room are one finding instead of one each.</summary>
internal static class PlacedObjects
{
    private const int MaxSectors = 10;

    private static readonly FindingFormat s_once = new("PlacedObjects.Once", "It is placed at {0}.");
    private static readonly FindingFormat s_several = new("PlacedObjects.Several", "It is placed {0} times in the room, at {1}.");

    /// <summary>Tells how many objects there are and on which sectors, in a sentence.</summary>
    /// <param name="objects">The objects of one kind in one room, at least one.</param>
    /// <returns>The sentence, with the first sectors of a long list.</returns>
    public static FindingText Describe(IReadOnlyList<PositionBasedObjectInstance> objects)
    {
        FindingText sectors = PlaceTexts.Sectors(objects.Select(static instance => instance.SectorPosition), MaxSectors);

        return objects.Count == 1 ? s_once.With(sectors) : s_several.With(objects.Count, sectors);
    }
}
