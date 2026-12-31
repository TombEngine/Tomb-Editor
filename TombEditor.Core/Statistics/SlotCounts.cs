using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Statistics;

/// <summary>How many objects of a level use each slot of its wads.</summary>
/// <param name="Moveables">The number of the moveables of each slot, in the order of the slots.</param>
/// <param name="Statics">The number of the static meshes of each slot, in the order of the slots.</param>
public sealed record SlotCounts(IReadOnlyDictionary<WadMoveableId, int> Moveables, IReadOnlyDictionary<WadStaticId, int> Statics)
{
    /// <summary>Counts the objects of a level.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The counts.</returns>
    public static SlotCounts Of(Level level)
    {
        List<PositionBasedObjectInstance> objects = [.. level.ExistingRooms.SelectMany(static room => room.Objects)];

        return new(Count(objects.OfType<MoveableInstance>().Select(static moveable => moveable.WadObjectId)), Count(objects.OfType<StaticInstance>().Select(static mesh => mesh.WadObjectId)));
    }

    private static SortedDictionary<TId, int> Count<TId>(IEnumerable<TId> ids)
        where TId : struct, IComparable<TId>
    {
        var counts = new SortedDictionary<TId, int>();

        foreach (TId id in ids)
            counts[id] = counts.GetValueOrDefault(id) + 1;

        return counts;
    }
}
