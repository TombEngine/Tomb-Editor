namespace TombLib.LevelData.Triggers;

/// <summary>A part of the setup of a trigger that an engine can have or not.</summary>
public enum TriggerPart
{
    /// <summary>When the trigger fires (<see cref="TriggerInstance.TriggerType"/>).</summary>
    TriggerType,

    /// <summary>What the trigger does (<see cref="TriggerInstance.TargetType"/>).</summary>
    TargetType,

    /// <summary>What the trigger does it to (<see cref="TriggerInstance.Target"/>).</summary>
    Target,

    /// <summary>The timer (<see cref="TriggerInstance.Timer"/>).</summary>
    Timer,

    /// <summary>The extra value (<see cref="TriggerInstance.Extra"/>).</summary>
    Extra
}
