#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Playability;
using TombLib.LevelData.Triggers;
using TombLib.NG;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks the triggers: those that the compiler leaves out because the engine does not have them, those that run an event set that is gone, timers and other values that the game does not take as they are meant, 
/// values that the setup trigger of their sector overrides, and sectors that wait for an object that is never ready (<see cref="AwaitedObjects"/>).
/// </summary>
/// <remarks>
/// <para>
/// A sector of the level file has one type, one timer, one one-shot flag and one set of code bits (<see cref="SectorTriggerChain"/>). A trigger with another value that its action would use
/// is a warning; a value that the action does not use, or that a camera, a flyby camera or an event stores itself, is none.
/// </para>
/// <para>
/// Beside a switch, key, pickup, heavy or condition trigger, plain triggers with the default values are the usual way to build a sector: the leading trigger holds the timer and the bits for
/// all of them. So only a value that was set on purpose is a warning there.
/// </para>
/// </remarks>
public sealed class TriggerCheck : ILevelCheck
{
    /// <summary>The id of the check.</summary>
    public const string CheckId = "triggers";

    private const byte AllCodeBits = 0x1F;

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public string Description
        => "Triggers: triggers that the compiler leaves out because the engine of the level does not have them, triggers that run an event set that does not exist, timers, extra values and flip maps that are too "
            + "large for the engine, and triggers whose type, timer, one-shot flag or code bits do nothing because another trigger of the sector sets them for the whole sector. "
            + "Also switch, key and pickup sectors whose first target is not the switch, the hole or the item that they wait for, and items that their pickup trigger does not notice because of their OCB.";

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
        => level.ExistingRooms.SelectMany(room => Check(room, level.Settings));

    private static IEnumerable<LevelFinding> Check(Room room, LevelSettings settings)
    {
        foreach (TriggerInstance trigger in room.Triggers)
        {
            if (!NgParameterInfo.TriggerIsValid(settings, trigger))
            {
                yield return new LevelFinding(CheckId, LevelFindingSeverity.Error, room, trigger.Area.Start,
                    $"The compiler leaves out the trigger '{trigger}': {settings.GameVersion} does not have its type or its target, or one of its values does not fit them.",
                    "Replace it with a trigger that the engine has, or delete it.");
            }
            else if (trigger.TargetType is TriggerTargetType.VolumeEvent or TriggerTargetType.GlobalEvent && TriggerEventSets.IndexOf(settings, trigger) < 0)
            {
                yield return new LevelFinding(CheckId, LevelFindingSeverity.Error, room, trigger.Area.Start,
                    $"The trigger '{trigger}' runs an event set that the level does not have, so the compiler leaves it out.",
                    "Name an event set that the level has, or delete the trigger.");
            }
            else
            {
                foreach (TriggerMisread misread in TriggerMisreads.Of(settings, trigger))
                    yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, trigger.Area.Start, misread.Problem, misread.Advice);
            }
        }

        foreach (SectorTimer timer in SectorTimer.MisreadIn(settings, room))
        {
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, timer.Sector, timer.Describe(settings),
                $"Give the trigger a timer in this range, or add a trigger with the target type {TriggerTargetType.TimerfieldNg} to the sector, which takes a longer time.");
        }

        // A trigger covers several sectors, so the same two triggers can meet more than once.
        var met = new HashSet<(TriggerInstance Setup, TriggerInstance Trigger)>();
        var awaiting = new HashSet<TriggerInstance>();

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                if (room.Sectors[x, z].Triggers.Count == 0)
                    continue;

                SectorTriggerChain chain = SectorTriggerChain.Of(settings, room.Sectors[x, z]);

                if (chain.Setup is not { } setup)
                    continue;

                if (AwaitedObjects.ProblemOf(settings, chain) is { } problem && awaiting.Add(setup))
                    yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, new VectorInt2(x, z), problem.Problem, problem.Advice);

                foreach (TriggerInstance trigger in chain.Triggers.Skip(1))
                {
                    if (met.Add((setup, trigger)) && OverriddenValues(setup, trigger, settings) is { Count: > 0 } values)
                        yield return Overridden(room, new VectorInt2(x, z), setup, trigger, values);
                }
            }
        }
    }

    // The values of a trigger that its action would use and that the setup trigger of the sector overrides, in words: what the trigger has and what the game uses.
    private static List<string> OverriddenValues(TriggerInstance setup, TriggerInstance trigger, LevelSettings settings)
    {
        var values = new List<string>();
        bool leads = TriggerInstance.LeadsSector(setup.TriggerType);

        // A second switch, key or pickup trigger does not wait for its object, even beside one of its type.
        bool waits = trigger.TriggerType is TriggerType.Switch or TriggerType.Key or TriggerType.Pickup;

        if (waits || (trigger.TriggerType != setup.TriggerType && !(leads && trigger.TriggerType == TriggerType.Trigger)))
            values.Add(waits && trigger.TriggerType == setup.TriggerType ? $"the type {trigger.TriggerType} (only the first one waits for its object)" : $"the type {trigger.TriggerType} (the game uses {setup.TriggerType})");

        if (UsesTimer(trigger, settings) && !StoresTimerElsewhere(setup, settings))
        {
            int timer = TimerOf(trigger);

            if (timer != TimerOf(setup) && !(leads && timer == 0))
                values.Add($"the timer {timer} (the game uses {TimerOf(setup)})");
        }

        if (UsesOneShot(trigger, settings) && trigger.OneShot != setup.OneShot && !(leads && !trigger.OneShot))
            values.Add(trigger.OneShot ? "one-shot (the game uses no one-shot)" : "no one-shot (the game uses one-shot)");

        if (UsesCodeBits(trigger) && SectorTriggerChain.HasCodeBits(settings, setup))
        {
            int bits = trigger.CodeBits & AllCodeBits;
            int setupBits = setup.CodeBits & AllCodeBits;

            if (bits != setupBits && !(leads && bits == AllCodeBits))
                values.Add($"the code bits {bits} (the game uses {setupBits})");
        }

        return values;
    }

    private static LevelFinding Overridden(Room room, VectorInt2 sector, TriggerInstance setup, TriggerInstance trigger, IReadOnlyList<string> values)
    {
        return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, sector,
            $"The game ignores these values of the trigger '{trigger}': {string.Join(", ", values)}. A sector has one type, timer, one-shot flag and set of code bits, and here they are those of the trigger '{setup}'.",
            "Give the values to the trigger that sets up the sector, when they are meant for the whole sector, or move this trigger to a sector of its own.");
    }

    private static int TimerOf(TriggerInstance trigger)
        => trigger.Timer is TriggerParameterUshort number ? number.Key : 0;

    private static bool UsesTimer(TriggerInstance trigger, LevelSettings settings) => trigger.TargetType switch
    {
        TriggerTargetType.Object => true,
        TriggerTargetType.FinishLevel => settings.Engine.Triggers.HasFinishTimer,
        TriggerTargetType.FlipEffect => !settings.Engine.Triggers.KeepsTimerOfEffects,
        _ => false
    };

    private static bool StoresTimerElsewhere(TriggerInstance setup, LevelSettings settings)
        => settings.Engine.Triggers.KeepsTimerOfEffects && (setup.TriggerType == TriggerType.ConditionNg || setup.TargetType is TriggerTargetType.FlipEffect or TriggerTargetType.ActionNg);

    private static bool UsesOneShot(TriggerInstance trigger, LevelSettings settings) => trigger.TargetType switch
    {
        TriggerTargetType.Object or TriggerTargetType.FlipMap => true,
        TriggerTargetType.PlayAudio => settings.Engine.Triggers.HasOneShotAudio,
        TriggerTargetType.FlipEffect or TriggerTargetType.ActionNg => settings.Engine.Triggers.HasOneShotEffects,
        _ => false
    };

    private static bool UsesCodeBits(TriggerInstance trigger)
        => trigger.TargetType is TriggerTargetType.Object or TriggerTargetType.FlipMap or TriggerTargetType.PlayAudio;
}
