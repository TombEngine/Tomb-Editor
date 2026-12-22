#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Triggers;

/// <summary>The event sets that triggers run by name (Tomb Engine).</summary>
public static class TriggerEventSets
{
    /// <summary>Gets the number of the event set that a trigger runs, in the list of its kind.</summary>
    /// <param name="settings">The settings of the level, which hold the event sets.</param>
    /// <param name="trigger">The trigger.</param>
    /// <returns>The number, or -1 when the level has no such event set, or when the trigger runs none.</returns>
    public static int IndexOf(LevelSettings settings, TriggerInstance trigger)
    {
        if (trigger.Target is not TriggerParameterString name)
            return -1;

        IReadOnlyList<EventSet> sets = trigger.TargetType switch
        {
            TriggerTargetType.VolumeEvent => settings.VolumeEventSets,
            TriggerTargetType.GlobalEvent => settings.GlobalEventSets,
            _ => []
        };

        for (int i = 0; i < sets.Count; i++)
        {
            if (sets[i].Name == name.Value)
                return i;
        }

        return -1;
    }
}
