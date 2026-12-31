#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Engines;
using TombLib.Wad;

namespace TombLib.LevelData.Analysis;

/// <summary>Tells which static meshes have a slot that the game has no place for (<see cref="ObjectRules.MaxStaticSlot"/>).</summary>
public static class StaticSlots
{
    private static readonly FindingFormat s_tooHigh = new("Statics.SlotTooHigh", "The static mesh {0} is in the slot {1}, but {2} has places for 0 to {3} only. The game can crash, or show another mesh or none.");
    private static readonly FindingFormat s_moveIt = new("Statics.MoveToSlot", "Move it to a slot from 0 to {0} in WadTool.");
    private static readonly FindingFormat s_unplaced = new("Statics.UnplacedSlotsTooHigh", "The level file also gets static meshes that are not placed, in the slots {0}, but {1} has places for 0 to {2} only. The game can crash, or show another mesh or none.");
    private static readonly FindingFormat s_leaveThemOut = new("Statics.LeaveOutUnplaced", "Turn on \"Remove unused objects from compiled level\" in the level settings, or delete them from the wad in WadTool.");

    /// <summary>Gets what helps against the static meshes of <see cref="ProblemOfUnplaced"/>, as a sentence.</summary>
    public static FindingText AdviceForUnplaced => s_leaveThemOut;

    /// <summary>Says what is wrong with the slot of a static mesh.</summary>
    /// <param name="instance">The placed static mesh.</param>
    /// <param name="engine">The engine of the level.</param>
    /// <returns>A sentence, or <see langword="null"/> when the game has a place for it.</returns>
    public static FindingText? ProblemOf(StaticInstance instance, EngineSpec engine)
        => engine.Objects.MaxStaticSlot is { } highest && instance.WadObjectId.TypeId > highest ? s_tooHigh.With(instance.ItemType, instance.WadObjectId.TypeId, engine.Name, highest) : null;

    /// <summary>Says what helps against such a slot.</summary>
    /// <param name="engine">The engine of the level, which has a highest slot.</param>
    /// <returns>A sentence.</returns>
    public static FindingText AdviceFor(EngineSpec engine)
        => s_moveIt.With(engine.Objects.MaxStaticSlot);

    /// <summary>
    /// Says which slots are wrong of the static meshes that are only in the wads. The level file gets every static mesh of the wads, and the game loads them all, unless the level leaves out the unused ones.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <returns>One sentence for all of them, or <see langword="null"/> when there are none.</returns>
    public static FindingText? ProblemOfUnplaced(Level level)
    {
        EngineSpec engine = level.Settings.Engine;

        if (engine.Objects.MaxStaticSlot is not { } highest || level.Settings.RemoveUnusedObjects)
            return null;

        HashSet<WadStaticId> placed = [.. level.ExistingRooms.SelectMany(static room => room.Objects.OfType<StaticInstance>()).Select(static instance => instance.WadObjectId)];
        uint[] slots = [.. level.Settings.WadGetAllStatics().Keys.Where(id => id.TypeId > highest && !placed.Contains(id)).Select(static id => id.TypeId)];

        return slots.Length == 0 ? null : s_unplaced.With(string.Join(", ", slots), engine.Name, highest);
    }
}
