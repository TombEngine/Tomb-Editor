#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Triggers;

/// <summary>Something of a trigger that the level file has and the game does not take as it is meant.</summary>
/// <param name="Problem">What the game does, as a sentence that names the trigger.</param>
/// <param name="Advice">What the level builder can do, as a sentence.</param>
public sealed record TriggerMisread(string Problem, string Advice);

/// <summary>
/// The values of a trigger that the editor does not offer for the engine of the level, but that a level can have, as from another engine or from an older version of the editor. The compilers still write
/// them, because the level may work with them. The compiler, the check of the level and the agent commands say the same about them.
/// </summary>
public static class TriggerMisreads
{
    /// <summary>Lists what the game does not take as the trigger means it.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="trigger">A trigger that the compiler writes.</param>
    /// <returns>The values, or nothing for a trigger that the game takes as it is.</returns>
    public static IEnumerable<TriggerMisread> Of(LevelSettings settings, TriggerInstance trigger)
    {
        EngineSpec engine = settings.Engine;

        if (TriggerExtra.DescribeMisread(settings, trigger) is { } extra)
            yield return new TriggerMisread(extra, "Give the trigger an extra value in this range.");

        if (engine.Triggers.MisreadTypes.Contains(trigger.TriggerType))
        {
            // TR1 is the only engine that takes one type as another, and an antipad is the only way in it to turn something off.
            yield return new TriggerMisread(
                $"The trigger '{trigger}' is of the type {trigger.TriggerType}, but {engine.Name} does not have it and takes it as {TriggerType.Trigger}: it turns its target on, not off.",
                $"Use the type {TriggerType.Antipad}, or delete the trigger.");
        }

        if (engine.Triggers.IgnoredTargetTypes.Contains(trigger.TargetType))
        {
            // TR5 is the only engine that ignores a target type.
            yield return new TriggerMisread(
                $"The trigger '{trigger}' has the target type {trigger.TargetType}, but {engine.Name} does nothing with it, so no secret is counted.",
                $"Delete the trigger. A secret of {engine.Name} is a gold rose (slot 223) that Lara picks up.");
        }

        if (engine.Triggers.FinishesToNextLevelOnly && trigger is { TargetType: TriggerTargetType.FinishLevel, Target: TriggerParameterUshort { Key: > 0 } level })
        {
            yield return new TriggerMisread(
                $"The trigger '{trigger}' finishes the level with the number {level.Key}, but {engine.Name} always goes to the next level of the script.",
                "Put the levels into this order in the script, and give the trigger the number 0.");
        }

        if (engine.Triggers.MaxFlipMap is { } maxFlipMap && trigger.NamesFlipMap() && trigger.Target is TriggerParameterUshort flipMap && flipMap.Key > maxFlipMap)
        {
            yield return new TriggerMisread(
                $"The trigger '{trigger}' names the flip map {flipMap.Key}, but {engine.Name} has room for 0 to {maxFlipMap} only. The game changes other data of its own instead, so the rooms may not flip as meant, or something else may break.",
                $"Give the trigger a flip map from 0 to {maxFlipMap}.");
        }
    }
}
