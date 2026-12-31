#nullable enable

using System;
using System.Linq;
using TombEditor.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Reads the values of a trigger that an extension sees, and gives the types of a trigger their names.
/// </summary>
public static class TriggerValues
{
    /// <summary>The highest code bits.</summary>
    public const int MaxCodeBits = 0x1F;

    private static readonly (LevelTriggerType Name, TriggerType Type)[] s_types =
    [
        (LevelTriggerType.Trigger, TriggerType.Trigger),
        (LevelTriggerType.Pad, TriggerType.Pad),
        (LevelTriggerType.Switch, TriggerType.Switch),
        (LevelTriggerType.Key, TriggerType.Key),
        (LevelTriggerType.Pickup, TriggerType.Pickup),
        (LevelTriggerType.Heavy, TriggerType.Heavy),
        (LevelTriggerType.Antipad, TriggerType.Antipad),
        (LevelTriggerType.Combat, TriggerType.Combat),
        (LevelTriggerType.Dummy, TriggerType.Dummy),
        (LevelTriggerType.Antitrigger, TriggerType.Antitrigger),
        (LevelTriggerType.HeavySwitch, TriggerType.HeavySwitch),
        (LevelTriggerType.HeavyAntitrigger, TriggerType.HeavyAntitrigger),
        (LevelTriggerType.Condition, TriggerType.ConditionNg),
        (LevelTriggerType.Skeleton, TriggerType.Skeleton),
        (LevelTriggerType.TightRope, TriggerType.TightRope),
        (LevelTriggerType.Crawl, TriggerType.Crawl),
        (LevelTriggerType.Climb, TriggerType.Climb),
        (LevelTriggerType.Monkey, TriggerType.Monkey)
    ];

    private static readonly (LevelTriggerTargetType Name, TriggerTargetType Type)[] s_targetTypes =
    [
        (LevelTriggerTargetType.Object, TriggerTargetType.Object),
        (LevelTriggerTargetType.Camera, TriggerTargetType.Camera),
        (LevelTriggerTargetType.Sink, TriggerTargetType.Sink),
        (LevelTriggerTargetType.FlipMap, TriggerTargetType.FlipMap),
        (LevelTriggerTargetType.FlipOn, TriggerTargetType.FlipOn),
        (LevelTriggerTargetType.FlipOff, TriggerTargetType.FlipOff),
        (LevelTriggerTargetType.Target, TriggerTargetType.Target),
        (LevelTriggerTargetType.FinishLevel, TriggerTargetType.FinishLevel),
        (LevelTriggerTargetType.PlayAudio, TriggerTargetType.PlayAudio),
        (LevelTriggerTargetType.FlipEffect, TriggerTargetType.FlipEffect),
        (LevelTriggerTargetType.Secret, TriggerTargetType.Secret),
        (LevelTriggerTargetType.Action, TriggerTargetType.ActionNg),
        (LevelTriggerTargetType.FlybyCamera, TriggerTargetType.FlyByCamera),
        (LevelTriggerTargetType.Parameter, TriggerTargetType.ParameterNg),
        (LevelTriggerTargetType.Fmv, TriggerTargetType.FmvNg),
        (LevelTriggerTargetType.TimerField, TriggerTargetType.TimerfieldNg),
        (LevelTriggerTargetType.VolumeEvent, TriggerTargetType.VolumeEvent),
        (LevelTriggerTargetType.GlobalEvent, TriggerTargetType.GlobalEvent)
    ];

    /// <summary>Reads a trigger.</summary>
    /// <param name="trigger">The trigger.</param>
    /// <param name="rules">What the triggers of the engine can have.</param>
    /// <param name="ids">Numbers the objects and the rooms.</param>
    /// <returns>Its values.</returns>
    public static LevelTrigger Read(TriggerInstance trigger, TriggerRules rules, LevelIds ids) => new()
    {
        Type = GetName(trigger.TriggerType),
        TargetType = GetName(trigger.TargetType),
        Target = Read(trigger.Target, ids),
        Timer = Read(trigger.Timer, ids),
        Extra = Read(trigger.Extra, ids),
        CodeBits = trigger.CodeBits & MaxCodeBits,
        IsOneShot = trigger.OneShot,
        Plugin = rules.HasPlugins && trigger.Plugin is TriggerParameterUshort plugin ? plugin.Key : null
    };

    /// <summary>Gets the type that an extension names.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The type, or <see langword="null"/> when there is none.</returns>
    public static TriggerType? FindType(LevelTriggerType name)
        => s_types.Where(pair => pair.Name == name).Select(static pair => (TriggerType?)pair.Type).FirstOrDefault();

    /// <summary>Gets the target type that an extension names.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The target type, or <see langword="null"/> when there is none.</returns>
    public static TriggerTargetType? FindTargetType(LevelTriggerTargetType name)
        => s_targetTypes.Where(pair => pair.Name == name).Select(static pair => (TriggerTargetType?)pair.Type).FirstOrDefault();

    /// <summary>Gets the name that extensions use for a type.</summary>
    /// <param name="type">The type.</param>
    /// <returns>The name, or <see langword="null"/> for a type that has none.</returns>
    public static LevelTriggerType? GetName(TriggerType type)
        => s_types.Where(pair => pair.Type == type).Select(static pair => (LevelTriggerType?)pair.Name).FirstOrDefault();

    /// <summary>Gets the name that extensions use for a target type.</summary>
    /// <param name="type">The target type.</param>
    /// <returns>The name, or <see langword="null"/> for a target type that has none.</returns>
    public static LevelTriggerTargetType? GetName(TriggerTargetType type)
        => s_targetTypes.Where(pair => pair.Type == type).Select(static pair => (LevelTriggerTargetType?)pair.Name).FirstOrDefault();

    /// <summary>Reads one of the values of a trigger.</summary>
    /// <param name="parameter">The value.</param>
    /// <param name="ids">Numbers the objects and the rooms.</param>
    /// <returns>The value for extensions. A negative number is stored in all 16 bits.</returns>
    public static TriggerValue Read(ITriggerParameter? parameter, LevelIds ids) => parameter switch
    {
        ObjectInstance instance => ids.GetId(instance),
        Room room => ids.GetId(room),
        TriggerParameterUshort number => (int)unchecked((short)number.Key),
        TriggerParameterString text => text.Value,
        _ => TriggerValue.None
    };
}
