#nullable enable

using System;
using TombLib.LevelData.Analysis.Placeables;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Triggers;

/// <summary>
/// The trigger type that a new trigger on a moveable starts with, when the editor fills it in from what the moveable is.
/// </summary>
public static class TriggerTypeDefaults
{
    /// <summary>Gets the trigger type that a new trigger on a moveable starts with.</summary>
    /// <param name="version">The engine of the level.</param>
    /// <param name="typeId">The slot id of the moveable.</param>
    /// <returns>
    /// <see cref="TriggerType.Key"/> for a key hole or an empty puzzle hole, <see cref="TriggerType.Switch"/> for a switch or a pulley, <see cref="TriggerType.Dummy"/> for a flat, tilt or
    /// custom bridge, and <see langword="null"/> for any other moveable, which starts with a plain trigger.
    /// </returns>
    public static TriggerType? OfMoveable(TRVersion.Game version, uint typeId)
    {
        if (IsKeyOrPuzzleHole(version, typeId))
            return TriggerType.Key;

        string name = TrCatalog.GetMoveableName(version, typeId).ToLowerInvariant();

        if (name.Contains("switch") || name.Contains("pulley"))
            return TriggerType.Switch;

        if (name.Contains("bridge") && (name.Contains("flat") || name.Contains("tilt") || name.Contains("custom")))
            return TriggerType.Dummy;

        return null;
    }

    // The names of the classic slots vary ("Lock 1", "Slot 1 empty", "KEY_HOLE1"), so a hole is known by the name of the Tomb Engine slot that the catalog of its engine
    // maps it to. A filled puzzle hole (PUZZLE_DONE) is not one: it takes no item.
    private static bool IsKeyOrPuzzleHole(TRVersion.Game version, uint typeId)
    {
        string? slot = version.Native() == TRVersion.Game.TombEngine
            ? TrCatalog.GetMoveableName(TRVersion.Game.TombEngine, typeId)
            : PlaceableCategories.TombEngineSlotOf(version, typeId);

        return slot is not null
            && (slot.StartsWith("KEY_HOLE", StringComparison.OrdinalIgnoreCase) || slot.StartsWith("PUZZLE_HOLE", StringComparison.OrdinalIgnoreCase));
    }
}
