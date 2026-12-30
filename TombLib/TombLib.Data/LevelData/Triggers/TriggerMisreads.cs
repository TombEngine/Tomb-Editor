#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Triggers;

/// <summary>Something of a trigger that the level file has and the game does not take as it is meant.</summary>
/// <param name="Problem">What the game does, as a sentence that names the trigger.</param>
/// <param name="Advice">What the level builder can do, as a sentence.</param>
public sealed record TriggerMisread(FindingText Problem, FindingText Advice);

/// <summary>
/// The values of a trigger that the editor does not offer for the engine of the level, but that a level can have, as from another engine or from an older version of the editor. The compilers still write
/// them, because the level may work with them. The compiler and the check of the level say the same about them.
/// </summary>
public static class TriggerMisreads
{
    private static readonly FindingFormat s_extraRange = new("Triggers.ExtraRange", "Give the trigger an extra value in this range.");
    private static readonly FindingFormat s_otherType = new("Triggers.OtherType", "The trigger '{0}' is of the type {1}, but {2} does not have it and takes it as {3}: it turns its target on, not off.");
    private static readonly FindingFormat s_useType = new("Triggers.UseType", "Use the type {0}, or delete the trigger.");
    private static readonly FindingFormat s_ignoredSecret = new("Triggers.IgnoredSecret", "The trigger '{0}' has the target type {1}, but {2} does nothing with it, so no secret is counted.");
    private static readonly FindingFormat s_goldRose = new("Triggers.GoldRose", "Delete the trigger. A secret of {0} is a gold rose (slot 223) that Lara picks up.");
    private static readonly FindingFormat s_nextLevelOnly = new("Triggers.NextLevelOnly", "The trigger '{0}' finishes the level with the number {1}, but {2} always goes to the next level.");
    private static readonly FindingFormat s_orderInScript = new("Triggers.OrderInScript", "Put the levels into this order, and give the trigger the number 0.");
    private static readonly FindingFormat s_flipMapTooHigh = new("Triggers.FlipMapTooHigh", "The trigger '{0}' names the flip map {1}, but {2} has room for 0 to {3} only. The game changes other data of its own instead, so the rooms may not flip as meant, or something else may break.");
    private static readonly FindingFormat s_flipMapRange = new("Triggers.FlipMapRange", "Give the trigger a flip map from 0 to {0}.");
    private static readonly FindingFormat s_harmfulEffect = new("Triggers.HarmfulEffect", "The trigger '{0}' names the flip effect {1}, which {2} cannot run from a trigger: the game may crash, or flip the rooms without end.");
    private static readonly FindingFormat s_harmlessEffects = new("Triggers.HarmlessEffects", "Use one of the flip effects {0}, or delete the trigger.");

    /// <summary>Lists what the game does not take as the trigger means it.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="trigger">A trigger that the compiler writes.</param>
    /// <returns>The values, or nothing for a trigger that the game takes as it is.</returns>
    public static IEnumerable<TriggerMisread> Of(LevelSettings settings, TriggerInstance trigger)
    {
        EngineSpec engine = settings.Engine;

        if (TriggerExtra.DescribeMisread(settings, trigger) is { } extra)
            yield return new TriggerMisread(extra, s_extraRange);

        if (engine.Triggers.MisreadTypes.Contains(trigger.TriggerType))
        {
            // TR1 is the only engine that takes one type as another, and an antipad is the only way in it to turn something off.
            yield return new TriggerMisread(s_otherType.With(trigger, trigger.TriggerType, engine.Name, TriggerType.Trigger), s_useType.With(TriggerType.Antipad));
        }

        if (engine.Triggers.IgnoredTargetTypes.Contains(trigger.TargetType))
        {
            // TR5 is the only engine that ignores a target type.
            yield return new TriggerMisread(s_ignoredSecret.With(trigger, trigger.TargetType, engine.Name), s_goldRose.With(engine.Name));
        }

        if (engine.Triggers.FinishesToNextLevelOnly && trigger is { TargetType: TriggerTargetType.FinishLevel, Target: TriggerParameterUshort { Key: > 0 } level })
            yield return new TriggerMisread(s_nextLevelOnly.With(trigger, level.Key, engine.Name), s_orderInScript);

        if (engine.Triggers.MaxFlipMap is { } maxFlipMap && trigger.NamesFlipMap() && trigger.Target is TriggerParameterUshort flipMap && flipMap.Key > maxFlipMap)
            yield return new TriggerMisread(s_flipMapTooHigh.With(trigger, flipMap.Key, engine.Name, maxFlipMap), s_flipMapRange.With(maxFlipMap));

        if (HasHarmfulEffect(engine, trigger))
            yield return new TriggerMisread(s_harmfulEffect.With(trigger, trigger.Target, engine.Name), s_harmlessEffects.With(string.Join(", ", engine.Triggers.HarmlessFlipEffects ?? [])));
    }

    /// <summary>Tells whether a trigger names a flip effect that does harm (<see cref="TriggerRules.HarmlessFlipEffects"/>).</summary>
    /// <param name="engine">The engine of the level.</param>
    /// <param name="trigger">The trigger.</param>
    /// <returns><see langword="true"/> for such a flip effect.</returns>
    internal static bool HasHarmfulEffect(EngineSpec engine, TriggerInstance trigger)
        => engine.Triggers.HarmlessFlipEffects is { } harmless && trigger is { TargetType: TriggerTargetType.FlipEffect, Target: TriggerParameterUshort effect } && !harmless.Contains(effect.Key);
}
