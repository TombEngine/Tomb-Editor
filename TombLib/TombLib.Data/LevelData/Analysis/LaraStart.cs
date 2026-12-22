#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;

namespace TombLib.LevelData.Analysis;

/// <summary>The Lara that the level starts with, as the analyses read it.</summary>
public static class LaraStart
{
    /// <summary>Gets every Lara (moveable 0) placed in the level, in the order of its rooms.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The placed Laras.</returns>
    public static IEnumerable<MoveableInstance> PlacedLaras(Level level)
        => level.ExistingRooms.SelectMany(static room => room.Objects).OfType<MoveableInstance>().Where(static moveable => moveable.WadObjectId == WadMoveableId.Lara);

    /// <summary>
    /// Gets the Lara that the analyses start from: the first one placed. With several, the compiler may keep another one, which the check of Lara warns about.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <returns>The Lara, or <see langword="null"/> when none is placed.</returns>
    public static MoveableInstance? Of(Level level)
        => PlacedLaras(level).FirstOrDefault();

    /// <summary>Tells whether the level can be played: the wads have Lara and a room holds her, as Build and play checks.</summary>
    /// <param name="level">The level.</param>
    /// <returns><see langword="true"/> when Lara is in the wads and placed in a room.</returns>
    public static bool IsPlayable(Level level)
        => level.Settings.WadTryGetMoveable(WadMoveableId.Lara) is not null && PlacedLaras(level).Any();
}
