using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.Engines;
using TombLib.NG;

namespace TombLib.Data.Tests.LevelData;

public partial class EngineRulesGoldenTests
{
    private const ushort SomeTimer = 5;

    private static readonly TriggerParameterUshort s_zero = new(0);

    // The targets of which the game may read a timer or a one-shot flag. The others take their values the same way in every engine or cannot stand in for one another.
    private static readonly TriggerTargetType[] s_targetsWithValues =
    [
        TriggerTargetType.Object,
        TriggerTargetType.FlipMap,
        TriggerTargetType.FinishLevel,
        TriggerTargetType.PlayAudio,
        TriggerTargetType.FlipEffect,
        TriggerTargetType.Secret,
        TriggerTargetType.ActionNg,
        TriggerTargetType.TimerfieldNg
    ];

    private static void AskAboutTriggers(EngineTable table)
    {
        table.Section("Triggers: what is offered");
        table.AskEach("offered as the type of a trigger: {0}", Enum.GetValues<TriggerType>(), static (game, type) => NgParameterInfo.GetTriggerTypeRange(SettingsOf(game)).Contains(type));
        table.AskEach("offered as the target of a trigger: {0}", Enum.GetValues<TriggerTargetType>(),
            static (game, target) => NgParameterInfo.GetTargetTypeRange(SettingsOf(game), TriggerType.Trigger).Contains(target));
        table.Ask("offered as the target of a trigger: FlyByCamera, with flybys turned into cinematic frames", static game => NgParameterInfo
            .GetTargetTypeRange(SettingsOf(game, static settings => settings.TrxConvertFlybysToCinematicFrames = true), TriggerType.Trigger).Contains(TriggerTargetType.FlyByCamera));
        table.Ask("targets offered for a trigger of the type ConditionNg", static game => string.Join(" ", NgParameterInfo.GetTargetTypeRange(SettingsOf(game), TriggerType.ConditionNg).Distinct()));

        table.Section("Triggers: what a value is picked from");
        table.AskEach("the target of a trigger with the target type {0}", Enum.GetValues<TriggerTargetType>(), static (game, target) => RangeOf(NgParameterInfo.GetTargetRange(SettingsOf(game), TriggerType.Trigger, target, s_zero, null)));
        table.AskEach("the timer of a trigger with the target type {0}", Enum.GetValues<TriggerTargetType>(), static (game, target) => RangeOf(NgParameterInfo.GetTimerRange(SettingsOf(game), TriggerType.Trigger, target, s_zero, null)));
        table.AskEach("how many numbers of {0} have a timer of their own to pick from", s_numbered.Keys,
            static (game, name) => CountRanges((type, target, number) => NgParameterInfo.GetTimerRange(SettingsOf(game), type, target, number, null), name));
        table.AskEach("how many numbers of {0} have an extra value", s_numbered.Keys,
            static (game, name) => CountRanges((type, target, number) => NgParameterInfo.GetExtraRange(SettingsOf(game), type, target, number, number, null, out _), name));
        table.AskEach("how many numbers of {0} have a target to pick from", s_numbered.Keys,
            static (game, name) => CountRanges((type, target, number) => NgParameterInfo.GetTargetRange(SettingsOf(game), type, target, number, null), name));
        table.Ask("can a trigger belong to a plugin", static game => EngineSpec.Of(game).Triggers.HasPlugins);
        table.Ask("the timer of a flip effect trigger that has no flip effect yet",
            static game => RangeOf(NgParameterInfo.GetTimerRange(SettingsOf(game), TriggerType.Trigger, TriggerTargetType.FlipEffect, null, null)));

        table.Section("Triggers: what turns a flip map or carries Lara");
        table.Ask("do FlipOn and FlipOff wait for all code bits", static game => EngineSpec.Of(game).Triggers.FlipOnNeedsCodeBits);
        table.Ask("flip effects that turn a flip map", static game => string.Join(" ", EngineSpec.Of(game).Triggers.FlippingEffects));
        table.Ask("slots of objects that turn a flip map by themselves", static game => string.Join(" ", EngineSpec.Of(game).Triggers.FlippingSlots));
        table.Ask("slots of objects that carry or throw Lara", static game => string.Join(" ", EngineSpec.Of(game).Triggers.CarryingSlots));

        table.Section("Triggers: what is left out of the level");
        table.AskEach("is it reported as left out: a trigger of the type {0}", Enum.GetValues<TriggerType>().Where(static type => type != TriggerType.ConditionNg), static (game, type) =>
        {
            RoomBuilder room = RoomIn(game);
            room.Add(new TriggerInstance(new RectangleInt2(1, 1, 1, 1)) { TriggerType = type, TargetType = TriggerTargetType.Object, Target = room.Add(MoveableOf(SomeMoveable)), Timer = s_zero });
            return new TriggerCheck().Run(room.Room.Level).Any();
        });
        table.Ask("reason why a trigger of the type Skeleton is left out", static game =>
        {
            RoomBuilder room = RoomIn(game);
            room.Add(new TriggerInstance(new RectangleInt2(1, 1, 1, 1)) { TriggerType = TriggerType.Skeleton, TargetType = TriggerTargetType.FlipMap, Target = s_zero, Timer = s_zero });
            return new TriggerCheck().Run(room.Room.Level).SingleOrDefault()?.Message;
        });
        table.AskEach("smallest flip effect that can have the timer {0}", new ushort[] { 0, SomeTimer }, static (game, timer) =>
        {
            RoomBuilder room = RoomIn(game);
            return FirstValid(room, TriggerTargetType.FlipEffect, timer)?.Target;
        });

        table.Section("Triggers: which values the game reads, in a sector whose first trigger has other ones");
        table.AskEach("the timer of a second trigger with the target {0} is reported as ignored", s_targetsWithValues,
            static (game, target) => IsReportedAsIgnored(game, target, static trigger => trigger.Timer = new TriggerParameterUshort(SomeTimer), SomeTimer, "the timer"));
        table.AskEach("the one-shot flag of a second trigger with the target {0} is reported as ignored", s_targetsWithValues,
            static (game, target) => IsReportedAsIgnored(game, target, static trigger => trigger.OneShot = true, 0, "one-shot"));
        table.AskEach("the code bits of a second trigger with the target {0} are reported as ignored", s_targetsWithValues,
            static (game, target) => IsReportedAsIgnored(game, target, static trigger => trigger.CodeBits = 1, 0, "the code bits"));
        table.Ask("the timer of an object trigger after a flip effect trigger is reported as ignored", static game =>
        {
            RoomBuilder room = RoomIn(game);

            if (FirstValid(room, TriggerTargetType.FlipEffect, 0) is not { } first)
                return null;

            room.Add(first);
            room.Add(new TriggerInstance(first.Area) { TargetType = TriggerTargetType.Object, Target = room.Add(MoveableOf(SomeMoveable)), Timer = new TriggerParameterUshort(SomeTimer) });
            return (bool?)new TriggerCheck().Run(room.Room.Level).Any(static finding => finding.Message.ToString().Contains("the timer", StringComparison.Ordinal));
        });
    }

    private static readonly Dictionary<string, (TriggerType Type, TriggerTargetType Target)> s_numbered = new()
    {
        ["a flip effect"] = (TriggerType.Trigger, TriggerTargetType.FlipEffect),
        ["an action"] = (TriggerType.Trigger, TriggerTargetType.ActionNg),
        ["a condition"] = (TriggerType.ConditionNg, TriggerTargetType.ParameterNg)
    };

    private static int CountRanges(Func<TriggerType, TriggerTargetType, TriggerParameterUshort, NgParameterRange> rangeOf, string name)
        => Enumerable.Range(0, 512).Count(number => !rangeOf(s_numbered[name].Type, s_numbered[name].Target, new TriggerParameterUshort((ushort)number)).IsEmpty);

    private static string RangeOf(NgParameterRange range)
        => range.Kind == NgParameterKind.FixedEnumeration ? $"a list of {range.FixedEnumeration.Count}" : range.Kind.ToString();

    // Null when the engine cannot have such a trigger.
    private static bool? IsReportedAsIgnored(TRVersion.Game game, TriggerTargetType target, Action<TriggerInstance> change, ushort timer, string value)
    {
        RoomBuilder room = RoomIn(game);
        MoveableInstance moveable = room.Add(MoveableOf(SomeMoveable));

        room.Add(new TriggerInstance(new RectangleInt2(1, 1, 1, 1)) { TargetType = TriggerTargetType.Object, Target = moveable, Timer = s_zero });

        if (FirstValid(room, target, timer) is not { } second)
            return null;

        change(second);
        room.Add(second);

        return new TriggerCheck().Run(room.Room.Level).Any(finding => finding.Message.ToString().Contains(value, StringComparison.Ordinal));
    }

    // The first trigger that the engine takes with a target type and a timer, not in the room yet; null when there is none.
    private static TriggerInstance? FirstValid(RoomBuilder room, TriggerTargetType targetType, ushort timer)
    {
        LevelSettings settings = room.Room.Level.Settings;
        ITriggerParameter?[] targets = targetType == TriggerTargetType.Object
            ? [room.Add(MoveableOf(SomeMoveable))]
            : [null, targetType == TriggerTargetType.ActionNg ? room.Add(MoveableOf(SomeMoveable)) : null, .. Enumerable.Range(0, 256).Select(static number => new TriggerParameterUshort((ushort)number))];

        foreach (ITriggerParameter? target in targets)
        {
            foreach (ITriggerParameter? extra in new ITriggerParameter?[] { null, s_zero })
            {
                var trigger = new TriggerInstance(new RectangleInt2(1, 1, 1, 1)) { TargetType = targetType, Target = target, Timer = new TriggerParameterUshort(timer), Extra = extra };

                if (target is not null && NgParameterInfo.TriggerIsValid(settings, trigger))
                    return trigger;

                trigger.Timer = null;

                if (timer == 0 && NgParameterInfo.TriggerIsValid(settings, trigger))
                    return trigger;
            }
        }

        return null;
    }
}
