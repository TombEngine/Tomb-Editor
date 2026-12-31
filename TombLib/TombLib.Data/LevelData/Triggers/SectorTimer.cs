#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis;

namespace TombLib.LevelData.Triggers;

/// <summary>
/// A timer of a sector that the game reads as another number, because its number has no room in the byte that the level file has for it. A game that reads the byte with a sign takes a timer
/// from -128 to 127 (<see cref="Engines.TriggerRules.HasSignedTimer"/>).
/// </summary>
/// <param name="Setup">The setup trigger, whose timer it is.</param>
/// <param name="Sector">The first sector of the room that has the timer.</param>
/// <param name="Timer">The timer as the trigger window shows it.</param>
/// <param name="ReadTimer">The timer that the game reads.</param>
public sealed record SectorTimer(TriggerInstance Setup, VectorInt2 Sector, int Timer, int ReadTimer)
{
    private static readonly FindingFormat s_misread = new("Triggers.TimerMisread", "The timer of the trigger '{0}' is {1}, but {2} reads it as {3}: it has room for a number from {4} to {5}.");

    /// <summary>Finds the timers of a room that the game reads as another number and uses, each of them once.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="room">The room.</param>
    /// <returns>The timers; none for an engine that is not known to read the timer with a sign.</returns>
    public static IEnumerable<SectorTimer> MisreadIn(LevelSettings settings, Room room)
    {
        if (!settings.Engine.Triggers.HasSignedTimer)
            yield break;

        // A trigger covers several sectors.
        var met = new HashSet<TriggerInstance>();

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                if (room.Sectors[x, z].Triggers.Count == 0)
                    continue;

                SectorTriggerChain chain = SectorTriggerChain.Of(settings, room.Sectors[x, z]);

                if (chain.Setup is not { Timer: TriggerParameterUshort number } setup || !UsesTimerOf(chain, setup))
                    continue;

                // A negative timer is stored in all 16 bits.
                int timer = unchecked((short)number.Key);
                int read = unchecked((sbyte)number.Key);

                if (timer != read && met.Add(setup))
                    yield return new SectorTimer(setup, new VectorInt2(x, z), timer, read);
            }
        }
    }

    // Conditions, effects and actions have a number of their own in the place of the timer, and a timer field replaces the timer of the sector.
    private static bool UsesTimerOf(SectorTriggerChain chain, TriggerInstance setup)
    {
        return setup.TriggerType != TriggerType.ConditionNg
            && setup.TargetType is not (TriggerTargetType.FlipEffect or TriggerTargetType.ActionNg)
            && chain.Triggers.Any(static trigger => trigger.TargetType is TriggerTargetType.Object or TriggerTargetType.FinishLevel)
            && !chain.Triggers.Any(static trigger => trigger.TargetType == TriggerTargetType.TimerfieldNg);
    }

    /// <summary>Says what is wrong with the timer.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>A sentence.</returns>
    public FindingText Describe(LevelSettings settings)
        => s_misread.With(Setup, Timer, settings.Engine.Name, ReadTimer, sbyte.MinValue, sbyte.MaxValue);
}
