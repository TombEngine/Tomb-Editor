#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Triggers;

/// <summary>What a trigger that is set off has to do with an object that one of its parameters names.</summary>
public enum TriggerNaming
{
    /// <summary>Nothing: no parameter of the trigger names the object.</summary>
    None,

    /// <summary>It names the object and leaves it as it is: a condition tests it, and a trigger with the target type "target" turns the camera to it.</summary>
    Mentions,

    /// <summary>It triggers the object as the sector says: it sets or clears the code bits of the object.</summary>
    Triggers,

    /// <summary>It does something with the object that only TRNG or a plugin of it knows: an action, a flip effect or a timer field. It does so whatever the code bits are.</summary>
    ActsOn
}

/// <summary>Tells how a trigger names an object. The object can be the target, the timer or the extra value of a TRNG trigger.</summary>
public static class TriggerNamings
{
    /// <summary>Gets the moveables that a trigger names, whatever it has to do with them.</summary>
    /// <param name="trigger">The trigger.</param>
    /// <returns>The moveables, each once.</returns>
    public static IEnumerable<MoveableInstance> NamedMoveables(this TriggerInstance trigger)
        => new[] { trigger.Target, trigger.Timer, trigger.Extra }.OfType<MoveableInstance>().Distinct();

    /// <summary>Tells how a trigger names an object.</summary>
    /// <param name="trigger">The trigger.</param>
    /// <param name="instance">The object.</param>
    /// <returns>What the trigger has to do with the object.</returns>
    public static TriggerNaming NamingOf(this TriggerInstance trigger, ObjectInstance instance)
    {
        if (trigger.TargetType == TriggerTargetType.Object && ReferenceEquals(trigger.Target, instance))
            return TriggerNaming.Triggers;

        if (!ReferenceEquals(trigger.Target, instance) && !ReferenceEquals(trigger.Timer, instance) && !ReferenceEquals(trigger.Extra, instance))
            return TriggerNaming.None;

        return trigger.TriggerType != TriggerType.ConditionNg
            && trigger.TargetType is TriggerTargetType.ActionNg or TriggerTargetType.FlipEffect or TriggerTargetType.TimerfieldNg
                ? TriggerNaming.ActsOn
                : TriggerNaming.Mentions;
    }
}
