#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis;

namespace TombLib.LevelData.Triggers;

/// <summary>
/// A flip effect that never starts, because its sector has no trigger that flips the rooms. TR1 starts the effect only when the triggers of the same sector have flipped the rooms
/// (<see cref="Engines.TriggerRules.NeedsFlipForEffects"/>).
/// </summary>
/// <param name="Trigger">The trigger with the flip effect.</param>
/// <param name="Sector">The first sector of the room where nothing flips the rooms.</param>
public sealed record LoneFlipEffect(TriggerInstance Trigger, VectorInt2 Sector)
{
    private static readonly FindingFormat s_problem = new("Triggers.EffectNeedsFlip", "The trigger '{0}' does nothing: {1} starts a flip effect only when the same sector also flips the rooms.");
    private static readonly FindingFormat s_addFlipMap = new("Triggers.AddFlipMap", "Add a trigger with a flip map to the sector, or delete this one.");

    /// <summary>Gets what can be done about it.</summary>
    public static FindingText Advice => s_addFlipMap;

    /// <summary>Finds the flip effects of a room that never start, each of them once. One that the game cannot run anyway is left to <see cref="TriggerMisreads"/>.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="room">The room.</param>
    /// <returns>The effects; none for an engine that also starts them alone.</returns>
    public static IEnumerable<LoneFlipEffect> In(LevelSettings settings, Room room)
    {
        if (!settings.Engine.Triggers.NeedsFlipForEffects)
            yield break;

        // A trigger covers several sectors.
        var met = new HashSet<TriggerInstance>();

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                if (room.Sectors[x, z].Triggers.Count == 0)
                    continue;

                TriggerInstance[] actions = [.. SectorTriggerChain.Of(settings, room.Sectors[x, z]).Actions];

                if (actions.Any(static trigger => trigger.NamesFlipMap()))
                    continue;

                foreach (TriggerInstance trigger in actions.Where(static trigger => trigger.TargetType == TriggerTargetType.FlipEffect))
                {
                    if (!TriggerMisreads.HasHarmfulEffect(settings.Engine, trigger) && met.Add(trigger))
                        yield return new LoneFlipEffect(trigger, new VectorInt2(x, z));
                }
            }
        }
    }

    /// <summary>Says what is wrong with the trigger.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>A sentence.</returns>
    public FindingText Describe(LevelSettings settings)
        => s_problem.With(Trigger, settings.Engine.Name);
}
