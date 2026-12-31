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
    private static readonly FindingFormat s_leftOut = new("Triggers.LeftOut", "The compiler leaves out the trigger '{0}': {1} does not take {2}.");
    private static readonly FindingFormat s_invalidType = new("Triggers.InvalidType", "the trigger type {0}");
    private static readonly FindingFormat s_invalidTargetType = new("Triggers.InvalidTargetType", "the target type {0}");
    private static readonly FindingFormat s_invalidTarget = new("Triggers.InvalidTarget", "its target ({0})");
    private static readonly FindingFormat s_invalidTimer = new("Triggers.InvalidTimer", "its timer ({0})");
    private static readonly FindingFormat s_invalidAction = new("Triggers.InvalidAction", "the action in its timer ({0})");
    private static readonly FindingFormat s_invalidCondition = new("Triggers.InvalidCondition", "the condition in its timer ({0})");
    private static readonly FindingFormat s_invalidExtra = new("Triggers.InvalidExtra", "its extra value ({0})");
    private static readonly FindingFormat s_noValue = new("Triggers.NoValue", "none");
    private static readonly FindingFormat s_replaceIt = new("Triggers.ReplaceIt", "Replace it with a trigger that the engine has, or delete it.");
    private static readonly FindingFormat s_noEventSet = new("Triggers.NoEventSet", "The trigger '{0}' runs an event set that the level does not have, so the compiler leaves it out.");
    private static readonly FindingFormat s_nameEventSet = new("Triggers.NameEventSet", "Name an event set that the level has, or delete the trigger.");
    private static readonly FindingFormat s_timerRange = new("Triggers.TimerRange", "Give the trigger a timer in this range.");
    private static readonly FindingFormat s_timerRangeOrField = new("Triggers.TimerRangeOrField", "Give the trigger a timer in this range, or add a trigger with the target type " + nameof(TriggerTargetType.TimerfieldNg) + " to the sector, which takes a longer time.");
    private static readonly FindingFormat s_typeNotFirst = new("Triggers.TypeNotFirst", "the type {0} (only the first one waits for its object)");
    private static readonly FindingFormat s_type = new("Triggers.TypeValue", "the type {0} (the game uses {1})");
    private static readonly FindingFormat s_timer = new("Triggers.TimerValue", "the timer {0} (the game uses {1})");
    private static readonly FindingFormat s_oneShot = new("Triggers.OneShotValue", "one-shot (the game uses no one-shot)");
    private static readonly FindingFormat s_noOneShot = new("Triggers.NoOneShotValue", "no one-shot (the game uses one-shot)");
    private static readonly FindingFormat s_codeBits = new("Triggers.CodeBitsValue", "the code bits {0} (the game uses {1})");
    private static readonly FindingFormat s_ignoredValues = new("Triggers.IgnoredValues", "The game ignores these values of the trigger '{0}': {1}. A sector has one type, timer, one-shot flag and set of code bits, and here they are those of the trigger '{2}'.");
    private static readonly FindingFormat s_giveToSetup = new("Triggers.GiveToSetup", "Give the values to the trigger that sets up the sector, when they are meant for the whole sector, or move this trigger to a sector of its own.");

    /// <summary>The id of the check.</summary>
    public const string CheckId = "triggers";

    private const byte AllCodeBits = 0x1F;

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name { get; } = new FindingFormat("Triggers.Name", "Triggers");

    /// <inheritdoc />
    public FindingText Description { get; } = new FindingFormat("Triggers.Description",
        "Looks for triggers that the game does not run as they are set up: the engine does not have them, a value has no room, or another trigger of the sector takes its place.");

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
        => level.ExistingRooms.SelectMany(room => Check(room, level.Settings));

    private static IEnumerable<LevelFinding> Check(Room room, LevelSettings settings)
    {
        foreach (TriggerInstance trigger in room.Triggers)
        {
            if (NgParameterInfo.FindInvalidPart(settings, trigger) is { } part)
            {
                yield return new LevelFinding(CheckId, LevelFindingSeverity.Error, room, trigger.Area.Start,
                    s_leftOut.With(trigger, settings.GameVersion, Describe(part, trigger)), s_replaceIt) { Object = trigger };
            }
            else if (trigger.TargetType is TriggerTargetType.VolumeEvent or TriggerTargetType.GlobalEvent && TriggerEventSets.IndexOf(settings, trigger) < 0)
            {
                yield return new LevelFinding(CheckId, LevelFindingSeverity.Error, room, trigger.Area.Start,
                    s_noEventSet.With(trigger), s_nameEventSet) { Object = trigger };
            }
            else
            {
                foreach (TriggerMisread misread in TriggerMisreads.Of(settings, trigger))
                    yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, trigger.Area.Start, misread.Problem, misread.Advice) { Object = trigger };
            }
        }

        FindingFormat timerAdvice = settings.Engine.Triggers.TargetTypes.Contains(TriggerTargetType.TimerfieldNg) ? s_timerRangeOrField : s_timerRange;

        foreach (SectorTimer timer in SectorTimer.MisreadIn(settings, room))
        {
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, timer.Sector, timer.Describe(settings), timerAdvice) { Object = timer.Setup };
        }

        foreach (LoneFlipEffect effect in LoneFlipEffect.In(settings, room))
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, effect.Sector, effect.Describe(settings), LoneFlipEffect.Advice) { Object = effect.Trigger };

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
                    yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, new VectorInt2(x, z), problem.Problem, problem.Advice) { Object = setup };

                foreach (TriggerInstance trigger in chain.Triggers.Skip(1))
                {
                    if (met.Add((setup, trigger)) && OverriddenValues(setup, trigger, settings) is { Count: > 0 } values)
                        yield return Overridden(room, new VectorInt2(x, z), setup, trigger, values);
                }
            }
        }
    }

    private static FindingText Describe(TriggerPart part, TriggerInstance trigger) => part switch
    {
        TriggerPart.TriggerType => s_invalidType.With(trigger.TriggerType),
        TriggerPart.TargetType => s_invalidTargetType.With(trigger.TargetType),
        TriggerPart.Target => s_invalidTarget.With(ValueOf(trigger.Target)),
        TriggerPart.Timer when trigger.TriggerType is TriggerType.ConditionNg => s_invalidCondition.With(ValueOf(trigger.Timer)),
        TriggerPart.Timer when trigger.TargetType is TriggerTargetType.ActionNg => s_invalidAction.With(ValueOf(trigger.Timer)),
        TriggerPart.Timer => s_invalidTimer.With(ValueOf(trigger.Timer)),
        _ => s_invalidExtra.With(ValueOf(trigger.Extra))
    };

    private static object ValueOf(ITriggerParameter? value)
        => value ?? (object)(FindingText)s_noValue;

    // The values of a trigger that its action would use and that the setup trigger of the sector overrides, in words: what the trigger has and what the game uses.
    private static List<FindingText> OverriddenValues(TriggerInstance setup, TriggerInstance trigger, LevelSettings settings)
    {
        var values = new List<FindingText>();
        bool leads = TriggerInstance.LeadsSector(setup.TriggerType);

        // A second switch, key or pickup trigger does not wait for its object, even beside one of its type.
        bool waits = trigger.TriggerType is TriggerType.Switch or TriggerType.Key or TriggerType.Pickup;

        if (waits || (trigger.TriggerType != setup.TriggerType && !(leads && trigger.TriggerType == TriggerType.Trigger)))
            values.Add(waits && trigger.TriggerType == setup.TriggerType ? s_typeNotFirst.With(trigger.TriggerType) : s_type.With(trigger.TriggerType, setup.TriggerType));

        if (UsesTimer(trigger, settings) && !StoresTimerElsewhere(setup, settings))
        {
            int timer = TimerOf(trigger);

            if (timer != TimerOf(setup) && !(leads && timer == 0))
                values.Add(s_timer.With(timer, TimerOf(setup)));
        }

        if (UsesOneShot(trigger, settings) && trigger.OneShot != setup.OneShot && !(leads && !trigger.OneShot))
            values.Add(trigger.OneShot ? s_oneShot : s_noOneShot);

        if (UsesCodeBits(trigger) && SectorTriggerChain.HasCodeBits(settings, setup))
        {
            int bits = trigger.CodeBits & AllCodeBits;
            int setupBits = setup.CodeBits & AllCodeBits;

            if (bits != setupBits && !(leads && bits == AllCodeBits))
                values.Add(s_codeBits.With(bits, setupBits));
        }

        return values;
    }

    private static LevelFinding Overridden(Room room, VectorInt2 sector, TriggerInstance setup, TriggerInstance trigger, IReadOnlyList<FindingText> values)
    {
        return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, sector,
            s_ignoredValues.With(trigger, FindingText.List(values), setup), s_giveToSetup) { Object = trigger };
    }

    private static int TimerOf(TriggerInstance trigger)
        => trigger.Timer is TriggerParameterUshort number ? number.Key : 0;

    private static bool UsesTimer(TriggerInstance trigger, LevelSettings settings) => trigger.TargetType switch
    {
        TriggerTargetType.Object => true,
        TriggerTargetType.FinishLevel => settings.Engine.Triggers.HasFinishTimer,
        TriggerTargetType.FlipEffect => !settings.Engine.Triggers.KeepsTimerOfEffects && !settings.Engine.Triggers.IgnoresTimerOfEffects,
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
