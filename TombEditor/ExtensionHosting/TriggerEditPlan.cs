#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// What an edit does to the triggers, once it passed the checks.
/// </summary>
internal sealed class TriggerEditPlan
{
    /// <summary>Gets the triggers to add, in the order of the changes, with their rooms.</summary>
    public List<(Room Room, TriggerInstance Trigger)> Additions { get; } = [];

    /// <summary>Gets the triggers that change.</summary>
    public List<TriggerChangePlan> Changes { get; } = [];

    /// <summary>Gets the triggers to delete.</summary>
    public List<TriggerInstance> Deletions { get; } = [];
}

/// <summary>A change of a trigger.</summary>
/// <param name="Trigger">The trigger.</param>
/// <param name="State">What it does after the edit.</param>
/// <param name="Area">The sectors that it gets, or <see langword="null"/> when they stay.</param>
internal sealed record TriggerChangePlan(TriggerInstance Trigger, TriggerState State, RectangleInt2? Area);

/// <summary>What a trigger does.</summary>
internal sealed record TriggerState
{
    /// <summary>Gets the type.</summary>
    public TriggerType Type { get; init; } = TriggerType.Trigger;

    /// <summary>Gets the target type.</summary>
    public TriggerTargetType TargetType { get; init; } = TriggerTargetType.Object;

    /// <summary>Gets the target.</summary>
    public ITriggerParameter? Target { get; init; }

    /// <summary>Gets the timer.</summary>
    public ITriggerParameter? Timer { get; init; }

    /// <summary>Gets the extra value.</summary>
    public ITriggerParameter? Extra { get; init; }

    /// <summary>Gets the plugin.</summary>
    public ITriggerParameter? Plugin { get; init; } = new TriggerParameterUshort(0);

    /// <summary>Gets the code bits.</summary>
    public byte CodeBits { get; init; } = TriggerValues.MaxCodeBits;

    /// <summary>Gets a value indicating whether the trigger works only once.</summary>
    public bool IsOneShot { get; init; }

    /// <summary>Gets the objects and the rooms that the trigger points at.</summary>
    public IEnumerable<ITriggerParameter> PointsAt => new[] { Target, Timer, Extra }.OfType<ITriggerParameter>().Where(static parameter => parameter is ObjectInstance or Room);

    /// <summary>Reads a trigger.</summary>
    /// <param name="trigger">The trigger.</param>
    /// <returns>What it does.</returns>
    public static TriggerState Of(TriggerInstance trigger) => new()
    {
        Type = trigger.TriggerType,
        TargetType = trigger.TargetType,
        Target = trigger.Target,
        Timer = trigger.Timer,
        Extra = trigger.Extra,
        Plugin = trigger.Plugin,
        CodeBits = trigger.CodeBits,
        IsOneShot = trigger.OneShot
    };

    /// <summary>Tells whether two parameters are the same to the level, which does not keep the names of numbers.</summary>
    /// <param name="first">The first one.</param>
    /// <param name="second">The second one.</param>
    /// <returns><see langword="true"/> for the same object, room, number or text, or none twice.</returns>
    public static bool IsSame(ITriggerParameter? first, ITriggerParameter? second)
        => first is TriggerParameterUshort number && second is TriggerParameterUshort other ? number.Key == other.Key : Equals(first, second);

    /// <summary>Tells whether a trigger that does this is the same to the level as one that does something else.</summary>
    /// <param name="other">What the other one does.</param>
    /// <returns><see langword="true"/> when all values are the same.</returns>
    public bool IsSameAs(TriggerState other)
        => (Type, TargetType, CodeBits, IsOneShot) == (other.Type, other.TargetType, other.CodeBits, other.IsOneShot)
            && IsSame(Target, other.Target) && IsSame(Timer, other.Timer) && IsSame(Extra, other.Extra) && IsSame(Plugin, other.Plugin);

    /// <summary>Gives a trigger these values.</summary>
    /// <param name="trigger">The trigger.</param>
    public void Write(TriggerInstance trigger)
    {
        (trigger.TriggerType, trigger.TargetType) = (Type, TargetType);
        (trigger.Target, trigger.Timer, trigger.Extra, trigger.Plugin) = (Target, Timer, Extra, Plugin);
        (trigger.CodeBits, trigger.OneShot) = (CodeBits, IsOneShot);
    }
}
