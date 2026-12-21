#nullable enable

using TombLib.LevelData.Analysis.Spatial;

namespace TombLib.LevelData.Building;

/// <summary>What a change of floor height is for Lara, judged by a movement profile.</summary>
public enum FloorChange
{
    /// <summary>The two floors are at the same height.</summary>
    Level,

    /// <summary>A step that Lara walks up or down: at most <see cref="MovementProfile.StepHeight"/>.</summary>
    Step,

    /// <summary>A ledge that Lara climbs up: higher than a step and at most <see cref="MovementProfile.ClimbHeight"/>.</summary>
    Climb,

    /// <summary>A wall that Lara cannot climb from the floor: higher than <see cref="MovementProfile.ClimbHeight"/>.</summary>
    TooHigh,

    /// <summary>A drop deeper than a step that does not hurt Lara: at most <see cref="MovementProfile.SafeDropHeight"/>.</summary>
    Drop,

    /// <summary>A drop deeper than <see cref="MovementProfile.SafeDropHeight"/>, which hurts Lara.</summary>
    HurtingDrop
}

/// <summary>Judges changes of floor height by a movement profile.</summary>
public static class FloorChanges
{
    /// <summary>Gets what a change of floor height is for Lara.</summary>
    /// <param name="rise">How much higher the floor she goes to is, in world units; negative when it is lower.</param>
    /// <param name="profile">The movement limits.</param>
    /// <returns>The kind of change.</returns>
    public static FloorChange Of(int rise, MovementProfile profile)
    {
        if (rise == 0)
            return FloorChange.Level;

        if (rise >= -profile.StepHeight && rise <= profile.StepHeight)
            return FloorChange.Step;

        if (rise > 0)
            return rise <= profile.ClimbHeight ? FloorChange.Climb : FloorChange.TooHigh;

        return -rise <= profile.SafeDropHeight ? FloorChange.Drop : FloorChange.HurtingDrop;
    }

    /// <summary>Describes a change of floor height in words, with its size.</summary>
    /// <param name="rise">How much higher the floor she goes to is, in world units; negative when it is lower.</param>
    /// <param name="profile">The movement limits.</param>
    /// <returns>For example "a climb of 768 units up".</returns>
    public static string Describe(int rise, MovementProfile profile) => Of(rise, profile) switch
    {
        FloorChange.Level => "level",
        FloorChange.Step => rise > 0 ? $"a step of {rise} units up" : $"a step of {-rise} units down",
        FloorChange.Climb => $"a climb of {rise} units up (more than the step of {profile.StepHeight})",
        FloorChange.TooHigh => $"a wall of {rise} units, higher than the climb of {profile.ClimbHeight}",
        FloorChange.Drop => $"a drop of {-rise} units",
        _ => $"a drop of {-rise} units that hurts Lara (more than {profile.SafeDropHeight})"
    };
}
