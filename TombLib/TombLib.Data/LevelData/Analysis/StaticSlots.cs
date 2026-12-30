#nullable enable

using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Analysis;

/// <summary>Tells which static meshes have a slot that the game has no place for (<see cref="ObjectRules.MaxStaticSlot"/>).</summary>
public static class StaticSlots
{
    private static readonly FindingFormat s_tooHigh = new("Statics.SlotTooHigh", "The static mesh {0} is in the slot {1}, but {2} has places for 0 to {3} only. The game can crash, or show another mesh or none.");
    private static readonly FindingFormat s_moveIt = new("Statics.MoveToSlot", "Move it to a slot from 0 to {0} in WadTool.");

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
}
